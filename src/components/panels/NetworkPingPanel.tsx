import React, { useState, useEffect } from 'react';
import { BufferbloatTestResult, HardwareSpecs, MtrRouteReport, NetworkHealth } from '../../types';
import { runMtrToValveRelay } from '../../services/networkProber';
import { MetricsHistoryEntry } from '../../services/metricsHistory';
import {
  buildDnsSwitchPowerShell,
  buildEmergencyWinsockResetPowerShell,
  buildPremierSdrPingFixPowerShell,
  buildMtuAndTcpOptimizerPowerShell,
  buildDpiBypassHelperPowerShell,
} from '../../data/optimizationScript';
import { Globe, RotateCw, Check, Zap, ShieldCheck, Copy, AlertTriangle, Radio, Activity, History, Trash2 } from 'lucide-react';
import { copyToClipboard } from '../../utils/clipboard';

interface NetworkPingPanelProps {
  specs: HardwareSpecs;
  network: NetworkHealth;
  onRetestNetwork: () => void;
  activeDnsPreset: 'cloudflare' | 'google' | 'auto';
  onSwitchDns: (preset: 'cloudflare' | 'google' | 'auto') => void;
  networkTweaksApplied: boolean;
  onApplyNetworkTweaks: (options: {
    nagle: boolean;
    nicPower: boolean;
    qos46: boolean;
    flushDns: boolean;
  }) => void;
  onEmergencyWinsockReset: () => void;
  bufferbloatResult: BufferbloatTestResult | null;
  isTestingBufferbloat: boolean;
  onRunBufferbloatTest: () => void;
  metricsHistory: MetricsHistoryEntry[];
  onClearMetricsHistory: () => void;
  onLog: (msg: string) => void;
}

export const NetworkPingPanel: React.FC<NetworkPingPanelProps> = ({
  specs,
  network,
  onRetestNetwork,
  activeDnsPreset,
  onSwitchDns,
  networkTweaksApplied,
  onApplyNetworkTweaks,
  onEmergencyWinsockReset,
  bufferbloatResult,
  isTestingBufferbloat,
  onRunBufferbloatTest,
  metricsHistory,
  onClearMetricsHistory,
  onLog,
}) => {
  const [beforeBaseline, setBeforeBaseline] = useState<{
    avgPing: number;
    jitter: number;
    packetLossPercent: number;
  } | null>(null);

  const [chkNagle, setChkNagle] = useState(true);
  const [chkNicPower, setChkNicPower] = useState(true);
  const [chkQos46, setChkQos46] = useState(false);
  const [mtrRegion, setMtrRegion] = useState<string>('frankfurt');
  const [isRunningMtr, setIsRunningMtr] = useState(false);
  const [mtrReport, setMtrReport] = useState<MtrRouteReport | null>(null);
  const [mtrError, setMtrError] = useState<string | null>(null);

  const handleRunMtr = async () => {
    setIsRunningMtr(true);
    setMtrError(null);
    try {
      const report = await runMtrToValveRelay(mtrRegion);
      setMtrReport(report);
      onLog(`[MTR] ${report.regionName} (${report.targetHost}): ${report.verdict}`);
    } catch (err) {
      setMtrError(err instanceof Error ? err.message : 'Ошибка запроса MTR');
    } finally {
      setIsRunningMtr(false);
    }
  };
  const [chkFlushDns, setChkFlushDns] = useState(true);
  const [copiedCmd, setCopiedCmd] = useState(false);
  const [copiedSdrCmd, setCopiedSdrCmd] = useState(false);
  const [copiedMtuCmd, setCopiedMtuCmd] = useState(false);
  const [copiedDpiCmd, setCopiedDpiCmd] = useState(false);
  const [confirmWinsockOpen, setConfirmWinsockOpen] = useState(false);
  const [winsockDone, setWinsockDone] = useState(false);

  useEffect(() => {
    if (!beforeBaseline && network.statusRating !== 'untested' && network.avgPing > 0) {
      setBeforeBaseline({
        avgPing: network.avgPing,
        jitter: network.jitter,
        packetLossPercent: network.packetLossPercent,
      });
    }
  }, [beforeBaseline, network.statusRating, network.avgPing, network.jitter, network.packetLossPercent]);

  const handleSetBeforeNow = () => {
    if (network.avgPing > 0) {
      setBeforeBaseline({
        avgPing: network.avgPing,
        jitter: network.jitter,
        packetLossPercent: network.packetLossPercent,
      });
      onLog(`[Network] Точка «ДО» зафиксирована: Пинг ${network.avgPing}ms, Jitter ±${network.jitter}ms.`);
    }
    onRetestNetwork();
  };

  const handleCopyFullNetScript = () => {
    const parts: string[] = [buildDnsSwitchPowerShell(activeDnsPreset)];
    if (chkNagle) {
      parts.push(
        `Get-ChildItem "HKLM:\\SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces" | Where-Object { $p = Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue; ($p.IPAddress -or $p.DhcpIPAddress) -and ($p.DefaultGateway -or $p.DhcpDefaultGateway) } | ForEach-Object { Set-ItemProperty $_.PSPath -Name TCPNoDelay -Value 1 -Type DWord -ErrorAction SilentlyContinue }`
      );
    }
    if (chkNicPower) {
      parts.push(`Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Disable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue`);
    }
    parts.push(`Set-ItemProperty "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "NetworkThrottlingIndex" -Value 0xffffffff -Type DWord`);
    if (chkQos46) {
      parts.push(`New-NetQosPolicy -Name "CS2_QoS_DSCP46" -AppPathNameMatchCondition "cs2.exe" -DSCPAction 46 -ThrottleRateActionBitsPerSecond 0 -ErrorAction SilentlyContinue | Out-Null`);
    } else {
      parts.push(`Remove-NetQosPolicy -Name "CS2_QoS_DSCP46" -Confirm:$false -ErrorAction SilentlyContinue`);
    }
    if (chkFlushDns) parts.push(`ipconfig /flushdns`);

    void copyToClipboard(parts.join('\n'));
    setCopiedCmd(true);
    onLog('[Network] Скопирован безопасный PowerShell-пакет сетевых твиков (без перезагрузки и без winsock reset).');
    setTimeout(() => setCopiedCmd(false), 2000);
  };

  const handleCopyPremierSdrFix = () => {
    void copyToClipboard(buildPremierSdrPingFixPowerShell());
    setCopiedSdrCmd(true);
    onLog('[Premier SDR] Скопирован PowerShell-скрипт устранения скачков пинга до 1000 мс в Premier (удаление DSCP 46, отключение Teredo, Steam MaxPings=250).');
    setTimeout(() => setCopiedSdrCmd(false), 2400);
  };

  const pingDelta =
    beforeBaseline && network.avgPing > 0
      ? Number((beforeBaseline.avgPing - network.avgPing).toFixed(1))
      : null;
  const jitterDelta =
    beforeBaseline && network.avgPing > 0
      ? Number((beforeBaseline.jitter - network.jitter).toFixed(2))
      : null;

  return (
    <div className="space-y-4">
      {/* Ping & Jitter Before / After Comparison */}
      <div className="glass-panel rounded-2xl p-5 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <Globe className="w-4.5 h-4.5 text-[#2563EB]" />
              <span>Замер пинга и джиттера до игровых серверов (До / После)</span>
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              15 последовательных замеров RTT · Адаптер: {specs.networkType} ({specs.networkAdapterName})
            </p>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            <button
              onClick={handleSetBeforeNow}
              disabled={network.isTesting}
              data-htip="net_btn_before"
              className="px-3 py-1.5 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/10 text-xs font-semibold cursor-pointer disabled:opacity-50"
            >
              Замер ДО
            </button>
            <button
              onClick={onRetestNetwork}
              disabled={network.isTesting}
              data-htip="net_btn_after"
              className="px-3.5 py-1.5 rounded-xl bg-[#2563EB] hover:bg-blue-500 text-white text-xs font-bold flex items-center gap-1.5 cursor-pointer disabled:opacity-50 shadow-sm"
            >
              <RotateCw className={`w-3.5 h-3.5 ${network.isTesting ? 'animate-spin' : ''}`} />
              <span>{network.isTesting ? 'Замер 15 зондов...' : 'Замер ПОСЛЕ'}</span>
            </button>
          </div>
        </div>

        {/* Before vs After Cards */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
          <div data-htip="net_card_before" className="p-4 rounded-xl glass-subpanel space-y-2.5 cursor-help">
            <div className="flex items-center justify-between">
              <span className="text-xs font-bold text-slate-400 uppercase font-mono">
                До оптимизации (База)
              </span>
              <span className="text-[11px] font-mono text-slate-500">{network.selectedServer}</span>
            </div>
            <div className="grid grid-cols-3 gap-2 font-mono tabular-nums">
              <div>
                <span className="text-[10px] text-slate-500 block">ПИНГ</span>
                <span className="text-lg font-bold text-slate-300">
                  {beforeBaseline ? `${beforeBaseline.avgPing} ms` : '--'}
                </span>
              </div>
              <div>
                <span className="text-[10px] text-slate-500 block">JITTER</span>
                <span className="text-lg font-bold text-amber-400">
                  {beforeBaseline ? `±${beforeBaseline.jitter} ms` : '--'}
                </span>
              </div>
              <div>
                <span className="text-[10px] text-slate-500 block">ПОТЕРИ</span>
                <span className="text-lg font-bold text-slate-300">
                  {beforeBaseline ? `${beforeBaseline.packetLossPercent.toFixed(1)}%` : '--'}
                </span>
              </div>
            </div>
          </div>

          <div data-htip="net_card_after" className="p-4 rounded-xl bg-[#0B0F19]/75 border border-[#10B981]/35 space-y-2.5 cursor-help">
            <div className="flex items-center justify-between">
              <span className="text-xs font-bold text-[#10B981] uppercase font-mono">
                Текущий замер / После
              </span>
              {pingDelta !== null && (
                <span className="text-[11px] font-mono text-[#10B981] tabular-nums">
                  {pingDelta >= 0 ? `-${pingDelta} ms` : `+${Math.abs(pingDelta)} ms`} · Jitter{' '}
                  {jitterDelta !== null && jitterDelta >= 0 ? `-${jitterDelta} ms` : ''}
                </span>
              )}
            </div>
            <div className="grid grid-cols-3 gap-2 font-mono tabular-nums">
              <div>
                <span className="text-[10px] text-slate-500 block">ПИНГ</span>
                <span className="text-lg font-bold text-white">
                  {network.statusRating === 'untested' ? '--' : `${network.avgPing} ms`}
                </span>
              </div>
              <div>
                <span className="text-[10px] text-slate-500 block">JITTER</span>
                <span
                  className={`text-lg font-bold ${
                    network.jitter <= 3.5 ? 'text-[#10B981]' : 'text-amber-400'
                  }`}
                >
                  {network.statusRating === 'untested' ? '--' : `±${network.jitter} ms`}
                </span>
              </div>
              <div>
                <span className="text-[10px] text-slate-500 block">ПОТЕРИ</span>
                <span
                  className={`text-lg font-bold ${
                    network.packetLossPercent === 0 ? 'text-[#10B981]' : 'text-rose-400'
                  }`}
                >
                  {network.statusRating === 'untested' ? '--' : `${network.packetLossPercent.toFixed(1)}%`}
                </span>
              </div>
            </div>
          </div>
        </div>

        {/* 15-Probe Sparkline */}
        <div data-htip="net_sparkline" className="glass-subpanel p-2.5 rounded-xl cursor-help">
          <div className="flex items-end justify-between h-9 gap-1">
            {network.probes.length === 0 ? (
              <div className="w-full text-center text-[11px] text-slate-500 font-mono self-center">
                Ожидание замера 15 пакетов...
              </div>
            ) : (
              network.probes.map((probe, idx) => {
                const maxH = 34;
                const maxSeen = Math.max(40, ...network.probes.map((p) => p.latencyMs));
                const h = probe.lost
                  ? maxH
                  : Math.max(5, Math.min(maxH, (probe.latencyMs / maxSeen) * maxH));
                return (
                  <div key={idx} className="flex-1 flex flex-col justify-end items-center group relative">
                    <div
                      style={{ height: `${h}px` }}
                      className={`w-full rounded-t-xs transition-all ${
                        probe.lost
                          ? 'bg-rose-500'
                          : probe.latencyMs > network.avgPing + 5
                            ? 'bg-amber-400'
                            : 'bg-[#10B981]'
                      }`}
                    />
                  </div>
                );
              })
            )}
          </div>
        </div>
        {/* Primary 1-Click Network Actions */}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5 pt-1">
          <button
            onClick={() =>
              onApplyNetworkTweaks({
                nagle: chkNagle,
                nicPower: chkNicPower,
                qos46: chkQos46,
                flushDns: chkFlushDns,
              })
            }
            data-htip="net_btn_apply"
            className="py-3 px-4 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-lg shadow-[#10B981]/20"
          >
            <Zap className="w-4 h-4" />
            <span>
              {networkTweaksApplied
                ? '✓ Буст сети применён — замерить снова'
                : '🌐 Применить буст сети в 1 клик'}
            </span>
          </button>

          <button
            onClick={handleCopyPremierSdrFix}
            data-htip="net_btn_premier_sdr"
            className="py-3 px-4 rounded-xl bg-cyan-950/60 hover:bg-cyan-900/70 text-cyan-200 border border-cyan-500/45 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer"
          >
            {copiedSdrCmd ? <Check className="w-4 h-4 text-emerald-400" /> : <Radio className="w-4 h-4 text-cyan-400" />}
            <span>
              {copiedSdrCmd
                ? 'Скрипт фикса Premier SDR скопирован!'
                : '🎯 Починить пинг 1000 мс в Premier (SDR)'}
            </span>
          </button>
        </div>
      </div>

      {/* Collapsed Advanced Settings: DNS Switcher, Checkboxes, PS1 & Emergency Winsock */}
      <details className="glass-panel rounded-2xl p-4 sm:p-5">
        <summary className="text-xs sm:text-sm font-bold text-slate-200 cursor-pointer select-none flex items-center justify-between gap-2">
          <span className="flex items-center gap-2">
            <ShieldCheck className="w-4 h-4 text-[#10B981]" />
            <span>Дополнительные настройки сети (DNS, отдельные галочки, PS1 и сброс Winsock)</span>
          </span>
          <span className="text-[11px] font-mono text-slate-400">Раскрыть ▾</span>
        </summary>

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-4 pt-4">
          {/* Fast DNS Switcher */}
          <div className="lg:col-span-5 glass-subpanel rounded-2xl p-4 space-y-3">
            <div>
              <h3 className="text-sm font-bold text-slate-100">Переключатель DNS</h3>
              <p className="text-xs text-[#3B82F6] font-mono mt-0.5">
                Активен:{' '}
                {activeDnsPreset === 'cloudflare'
                  ? 'Cloudflare 1.1.1.1 / 1.0.0.1'
                  : activeDnsPreset === 'google'
                    ? 'Google 8.8.8.8 / 8.8.4.4'
                    : specs.currentDnsPreset || 'Авто (DHCP провайдера)'}
              </p>
            </div>

            <div className="space-y-2">
              <button
                onClick={() => onSwitchDns('cloudflare')}
                data-htip="net_dns_cloudflare"
                className={`w-full p-2.5 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
                  activeDnsPreset === 'cloudflare'
                    ? 'bg-[#2563EB]/20 text-white border-[#2563EB]'
                    : 'bg-[#0B0F19]/70 text-slate-300 border-white/10 hover:bg-white/5'
                }`}
              >
                <span>⚡ Cloudflare DNS (1.1.1.1 / 1.0.0.1)</span>
                {activeDnsPreset === 'cloudflare' && <Check className="w-4 h-4 text-[#10B981]" />}
              </button>

              <button
                onClick={() => onSwitchDns('google')}
                data-htip="net_dns_google"
                className={`w-full p-2.5 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
                  activeDnsPreset === 'google'
                    ? 'bg-[#2563EB]/20 text-white border-[#2563EB]'
                    : 'bg-[#0B0F19]/70 text-slate-300 border-white/10 hover:bg-white/5'
                }`}
              >
                <span>🌐 Google Public DNS (8.8.8.8 / 8.8.4.4)</span>
                {activeDnsPreset === 'google' && <Check className="w-4 h-4 text-[#10B981]" />}
              </button>

              <button
                onClick={() => onSwitchDns('auto')}
                data-htip="net_dns_auto"
                className={`w-full p-2.5 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
                  activeDnsPreset === 'auto'
                    ? 'bg-[#2563EB]/20 text-white border-[#2563EB]'
                    : 'bg-[#0B0F19]/70 text-slate-300 border-white/10 hover:bg-white/5'
                }`}
              >
                <span>🔄 Автоматически (DHCP провайдера)</span>
                {activeDnsPreset === 'auto' && <Check className="w-4 h-4 text-[#10B981]" />}
              </button>
            </div>
          </div>

          {/* Network Tweaks + Winsock Reset */}
          <div className="lg:col-span-7 glass-subpanel rounded-2xl p-4 flex flex-col justify-between space-y-4">
            <div className="space-y-2.5">
              <div className="flex items-center justify-between gap-2">
                <h3 className="text-sm font-bold text-slate-100">Твики и аварийный сброс</h3>
                <button
                  onClick={handleCopyFullNetScript}
                  data-htip="net_copy_ps1"
                  className="px-2.5 py-1 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 text-[11px] font-mono flex items-center gap-1 cursor-pointer whitespace-nowrap"
                >
                  {copiedCmd ? <Check className="w-3 h-3 text-[#10B981]" /> : <Copy className="w-3 h-3" />}
                  <span>{copiedCmd ? 'Скопировано' : 'Копировать PS1'}</span>
                </button>
              </div>

              <div className="space-y-2 text-xs">
                <label data-htip="net_chk_nagle" className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                  <input
                    type="checkbox"
                    checked={chkNagle}
                    onChange={(e) => setChkNagle(e.target.checked)}
                    className="rounded accent-[#2563EB]"
                  />
                  <span>
                    Отключить алгоритм Нейгла (<code className="text-[#10B981] font-mono">TCPNoDelay=1</code> — только активный шлюз)
                  </span>
                </label>

                <label data-htip="net_chk_nic" className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                  <input
                    type="checkbox"
                    checked={chkNicPower}
                    onChange={(e) => setChkNicPower(e.target.checked)}
                    className="rounded accent-[#2563EB]"
                  />
                  <span>Запретить энергосбережение сетевой карты (убирает скачки пинга и отвалы)</span>
                </label>

                <label data-htip="net_chk_qos" className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                  <input
                    type="checkbox"
                    checked={chkQos46}
                    onChange={(e) => setChkQos46(e.target.checked)}
                    className="rounded accent-[#2563EB]"
                  />
                  <span>
                    Включить QoS DSCP 46 для cs2.exe <span className="text-amber-300">(выкл. по умолчанию — может вызывать 1000 мс в Premier SDR)</span>
                  </span>
                </label>

                <label data-htip="net_chk_flushdns" className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                  <input
                    type="checkbox"
                    checked={chkFlushDns}
                    onChange={(e) => setChkFlushDns(e.target.checked)}
                    className="rounded accent-[#2563EB]"
                  />
                  <span>Очистить кэш DNS (<code className="text-[#3B82F6] font-mono">ipconfig /flushdns</code>)</span>
                </label>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => {
                    void copyToClipboard(buildMtuAndTcpOptimizerPowerShell());
                    setCopiedMtuCmd(true);
                    onLog('[MTU & TCP-Optimizer] Скопирован скрипт автоподбора MTU (1500/1492/1480), отключения *EEE/InterruptModeration и TCPNoDelay=1.');
                    setTimeout(() => setCopiedMtuCmd(false), 2200);
                  }}
                  className="py-2 px-3 rounded-xl bg-cyan-950/50 hover:bg-cyan-900/60 text-cyan-200 border border-cyan-500/35 text-[11px] font-bold flex items-center justify-center gap-1.5 cursor-pointer transition-colors"
                >
                  {copiedMtuCmd ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5 text-cyan-400" />}
                  <span>{copiedMtuCmd ? 'PS1 скопирован!' : '📡 Авто-MTU + EEE=0'}</span>
                </button>

                <button
                  type="button"
                  onClick={() => {
                    void copyToClipboard(buildDpiBypassHelperPowerShell());
                    setCopiedDpiCmd(true);
                    onLog('[Anti-DPI] Скопирован помощник проверки WinDivert и открытия официальных релизов bol-van/zapret и ValdikSS/GoodbyeDPI.');
                    setTimeout(() => setCopiedDpiCmd(false), 2200);
                  }}
                  className="py-2 px-3 rounded-xl bg-blue-950/50 hover:bg-blue-900/60 text-blue-200 border border-blue-500/35 text-[11px] font-bold flex items-center justify-center gap-1.5 cursor-pointer transition-colors"
                >
                  {copiedDpiCmd ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5 text-blue-400" />}
                  <span>{copiedDpiCmd ? 'PS1 скопирован!' : '🛡 Anti-DPI (zapret / GoodbyeDPI)'}</span>
                </button>
              </div>
            </div>

            <div className="space-y-2 pt-2 border-t border-white/10">
              {!confirmWinsockOpen ? (
                <button
                  onClick={() => setConfirmWinsockOpen(true)}
                  data-htip="net_btn_winsock"
                  className="w-full py-2 px-3 rounded-xl bg-rose-950/35 hover:bg-rose-950/55 text-rose-300 border border-rose-500/35 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer"
                >
                  <AlertTriangle className="w-3.5 h-3.5 text-rose-400" />
                  <span>⚠ Аварийный сброс сети (netsh winsock reset — требует перезагрузки)</span>
                </button>
              ) : (
                <div className="p-3 rounded-xl bg-rose-950/35 border border-rose-500/45 space-y-2 text-xs">
                  <p className="text-rose-200 font-semibold">
                    Сброс Winsock требует перезагрузки Windows и временно разрывает VPN. Выполнить только при поломке сети?
                  </p>
                  <div className="flex flex-wrap items-center gap-2">
                    <button
                      onClick={() => {
                        void copyToClipboard(buildEmergencyWinsockResetPowerShell());
                        onEmergencyWinsockReset();
                        setWinsockDone(true);
                        setConfirmWinsockOpen(false);
                      }}
                      className="px-3 py-1.5 rounded-lg bg-rose-600 hover:bg-rose-500 text-white font-bold cursor-pointer"
                    >
                      Подтвердить (копировать команду &amp; записать в лог)
                    </button>
                    <button
                      onClick={() => setConfirmWinsockOpen(false)}
                      className="px-3 py-1.5 rounded-lg bg-white/10 hover:bg-white/15 text-slate-200 cursor-pointer"
                    >
                      Отмена
                    </button>
                  </div>
                </div>
              )}

              {winsockDone && (
                <p className="text-[11px] font-mono text-rose-300">
                  Команда <code className="text-white">netsh winsock reset</code> скопирована — после выполнения на ПК перезагрузите Windows.
                </p>
              )}
            </div>
          </div>
        </div>

        {/* Bufferbloat Load Test + Valve SDR Relays */}
        <div className="glass-subpanel rounded-2xl p-4 mt-4 space-y-3 border border-cyan-500/25">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
            <div>
              <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
                <Activity className="w-4 h-4 text-cyan-400" />
                <span>Bufferbloat под нагрузкой и таблица реле Valve SDR</span>
              </h3>
              <p className="text-[11px] text-slate-400 mt-0.5">
                Проверяет просадку пинга при загрузке канала (оценка A+/A/B/C) и реальный RTT до серверов CS2 в Европе.
              </p>
            </div>
            <button
              type="button"
              onClick={onRunBufferbloatTest}
              disabled={isTestingBufferbloat}
              className="px-3.5 py-2 rounded-xl bg-cyan-600 hover:bg-cyan-500 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-1.5 cursor-pointer disabled:opacity-60 shrink-0"
            >
              <RotateCw className={`w-3.5 h-3.5 ${isTestingBufferbloat ? 'animate-spin' : ''}`} />
              <span>{isTestingBufferbloat ? 'Тест канала и реле...' : '🌐 Тест Bufferbloat + Реле Valve SDR'}</span>
            </button>
          </div>

          {bufferbloatResult && (
            <div className="space-y-3 pt-1">
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
                <div className="p-2.5 rounded-xl bg-[#0B0F19]/80 border border-white/10">
                  <span className="text-[10px] font-mono text-slate-400 uppercase block">Оценка Bufferbloat</span>
                  <span
                    className={`text-lg font-extrabold font-mono ${
                      bufferbloatResult.grade === 'A+' || bufferbloatResult.grade === 'A'
                        ? 'text-emerald-400'
                        : bufferbloatResult.grade === 'B'
                          ? 'text-amber-400'
                          : 'text-rose-400'
                    }`}
                  >
                    {bufferbloatResult.grade}
                  </span>
                </div>
                <div className="p-2.5 rounded-xl bg-[#0B0F19]/80 border border-white/10">
                  <span className="text-[10px] font-mono text-slate-400 uppercase block">Простой → Нагрузка</span>
                  <span className="text-sm font-bold font-mono text-slate-100 tabular-nums">
                    {bufferbloatResult.idlePingMs} → {bufferbloatResult.loadedPingMs} ms
                  </span>
                </div>
                <div className="p-2.5 rounded-xl bg-[#0B0F19]/80 border border-white/10">
                  <span className="text-[10px] font-mono text-slate-400 uppercase block">Дельта Bufferbloat</span>
                  <span className="text-sm font-bold font-mono text-cyan-300 tabular-nums">
                    +{bufferbloatResult.deltaMs} ms
                  </span>
                </div>
                <div className="p-2.5 rounded-xl bg-[#0B0F19]/80 border border-white/10">
                  <span className="text-[10px] font-mono text-slate-400 uppercase block">Реком. MaxPing</span>
                  <span className="text-sm font-bold font-mono text-emerald-300 tabular-nums">
                    {bufferbloatResult.recommendedMaxPing} ms
                  </span>
                </div>
              </div>

              <p className="text-xs text-slate-300 font-mono">{bufferbloatResult.summary}</p>

              {bufferbloatResult.relays.length > 0 && (
                <div className="grid grid-cols-1 sm:grid-cols-5 gap-2">
                  {bufferbloatResult.relays.map((r) => (
                    <div
                      key={r.host}
                      className="p-2.5 rounded-xl bg-[#0B0F19]/80 border border-white/10 flex flex-col justify-between gap-1"
                    >
                      <div className="flex items-center justify-between gap-1">
                        <span className="text-xs font-bold text-slate-100 truncate">{r.regionName}</span>
                      </div>
                      <span
                        className={`text-sm font-extrabold font-mono tabular-nums ${
                          r.pingMs === null
                            ? 'text-slate-500'
                            : r.pingMs <= 45
                              ? 'text-emerald-400'
                              : r.pingMs <= 80
                                ? 'text-amber-400'
                                : 'text-rose-400'
                        }`}
                      >
                        {r.pingMs !== null ? `${r.pingMs} ms` : 'timeout'}
                      </span>
                    </div>
                  ))}
                </div>
              )}
            </div>
          )}
        </div>

        {/* WinMTR Hop-by-Hop Route Diagnostics to Valve SDR */}
        <div className="glass-subpanel rounded-2xl p-4 mt-4 space-y-3 border border-indigo-500/25">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2.5">
            <div>
              <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
                <Globe className="w-4 h-4 text-indigo-400" />
                <span>MTR-маршрут до Valve SDR (роутер → провайдер → сервер)</span>
              </h3>
              <p className="text-[11px] text-slate-400 mt-0.5">
                Помогает понять, где именно потери или скачки пинга: дома (роутер/Wi-Fi) или на узле провайдера.
              </p>
            </div>
            <div className="flex flex-wrap items-center gap-2 shrink-0">
              <select
                value={mtrRegion}
                onChange={(e) => setMtrRegion(e.target.value)}
                aria-label="Регион Valve SDR"
                className="px-2.5 py-2 rounded-xl bg-[#0B0F19]/90 border border-white/15 text-xs font-mono text-slate-100 focus:outline-none focus:border-indigo-400"
              >
                <option value="frankfurt">Frankfurt (DE)</option>
                <option value="stockholm">Stockholm (SE)</option>
                <option value="vienna">Vienna (AT)</option>
                <option value="helsinki">Helsinki (FI)</option>
                <option value="warsaw">Warsaw (PL)</option>
              </select>
              <button
                type="button"
                onClick={handleRunMtr}
                disabled={isRunningMtr}
                className="px-3.5 py-2 rounded-xl bg-indigo-600 hover:bg-indigo-500 text-white font-extrabold text-xs flex items-center gap-1.5 cursor-pointer disabled:opacity-60"
              >
                <RotateCw className={`w-3.5 h-3.5 ${isRunningMtr ? 'animate-spin' : ''}`} />
                <span>{isRunningMtr ? 'Трассировка...' : 'MTR маршрут до SDR'}</span>
              </button>
            </div>
          </div>

          {mtrError && (
            <p className="text-xs font-mono text-rose-300">Ошибка MTR: {mtrError}</p>
          )}

          {mtrReport && (
            <div className="space-y-2.5 pt-1">
              <div
                className={`p-2.5 rounded-xl border text-xs font-mono ${
                  mtrReport.suspectScope === 'local'
                    ? 'bg-amber-950/35 border-amber-500/40 text-amber-200'
                    : mtrReport.suspectScope === 'isp'
                      ? 'bg-rose-950/35 border-rose-500/40 text-rose-200'
                      : mtrReport.suspectScope === 'clean'
                        ? 'bg-emerald-950/30 border-emerald-500/35 text-emerald-200'
                        : 'bg-slate-900/60 border-white/15 text-slate-300'
                }`}
              >
                {mtrReport.verdict}
              </div>
              <div className="overflow-x-auto">
                <table className="w-full text-left text-[11px] font-mono">
                  <thead>
                    <tr className="text-slate-400 border-b border-white/10">
                      <th className="py-1.5 pr-3">Хоп</th>
                      <th className="py-1.5 pr-3">Узел (IP)</th>
                      <th className="py-1.5 pr-3">Потери</th>
                      <th className="py-1.5 pr-3">Средний</th>
                      <th className="py-1.5">Пик</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-white/5 tabular-nums">
                    {mtrReport.hops.map((hop) => (
                      <tr key={hop.hop}>
                        <td className="py-1.5 pr-3 text-slate-400">#{hop.hop}</td>
                        <td className="py-1.5 pr-3 text-slate-100">{hop.host}</td>
                        <td
                          className={`py-1.5 pr-3 font-bold ${
                            hop.lossPercent >= 25
                              ? 'text-rose-400'
                              : hop.lossPercent > 0
                                ? 'text-amber-400'
                                : 'text-emerald-400'
                          }`}
                        >
                          {hop.lossPercent}%
                        </td>
                        <td className="py-1.5 pr-3 text-cyan-300">
                          {hop.avgMs !== null ? `${hop.avgMs} ms` : '—'}
                        </td>
                        <td className="py-1.5 text-slate-200">
                          {hop.maxMs !== null ? `${hop.maxMs} ms` : '—'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>

        {/* Local Metrics History ("До / После" Over Time) */}
        <div className="glass-subpanel rounded-2xl p-4 mt-4 space-y-2.5 border border-white/10">
          <div className="flex items-center justify-between gap-2 flex-wrap">
            <h3 className="text-xs sm:text-sm font-bold text-slate-100 flex items-center gap-2">
              <History className="w-4 h-4 text-blue-400" />
              <span>История замеров «До / После» (локально, до 30 снимков)</span>
            </h3>
            {metricsHistory.length > 0 && (
              <button
                type="button"
                onClick={onClearMetricsHistory}
                className="px-2.5 py-1 rounded-lg bg-rose-950/35 hover:bg-rose-950/60 text-rose-300 border border-rose-500/30 text-[11px] font-semibold flex items-center gap-1 cursor-pointer"
              >
                <Trash2 className="w-3 h-3" />
                <span>Очистить</span>
              </button>
            )}
          </div>

          {metricsHistory.length === 0 ? (
            <p className="text-xs text-slate-400">
              Снимки появятся автоматически после замеров сети, FPS-теста или буста ПК/CS2.
            </p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-[11px] font-mono">
                <thead>
                  <tr className="text-slate-400 border-b border-white/10">
                    <th className="py-1.5 pr-3">Время</th>
                    <th className="py-1.5 pr-3">Событие</th>
                    <th className="py-1.5 pr-3">Пинг</th>
                    <th className="py-1.5 pr-3">Jitter</th>
                    <th className="py-1.5 pr-3">Bloat</th>
                    <th className="py-1.5">Индекс</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-white/5 text-slate-200 tabular-nums">
                  {[...metricsHistory]
                    .slice(-8)
                    .reverse()
                    .map((item) => (
                      <tr key={item.id}>
                        <td className="py-1.5 pr-3 text-slate-400 whitespace-nowrap">{item.displayTime}</td>
                        <td className="py-1.5 pr-3 text-slate-100">{item.label}</td>
                        <td className="py-1.5 pr-3 text-cyan-300">{item.pingMs > 0 ? `${item.pingMs} ms` : '—'}</td>
                        <td className="py-1.5 pr-3 text-amber-300">{item.jitterMs > 0 ? `±${item.jitterMs} ms` : '—'}</td>
                        <td className="py-1.5 pr-3 text-emerald-300">{item.bufferbloatGrade || '—'}</td>
                        <td className="py-1.5 text-emerald-400 font-bold">{item.readinessScore}%</td>
                      </tr>
                    ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </details>
    </div>
  );
};
