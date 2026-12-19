import React, { useState, useEffect } from 'react';
import { HardwareSpecs, NetworkHealth } from '../../types';
import {
  buildDnsSwitchPowerShell,
  buildEmergencyWinsockResetPowerShell,
} from '../../data/optimizationScript';
import { Globe, RotateCw, Check, Zap, ShieldCheck, Copy, AlertTriangle } from 'lucide-react';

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
  onLog,
}) => {
  const [beforeBaseline, setBeforeBaseline] = useState<{
    avgPing: number;
    jitter: number;
    packetLossPercent: number;
  } | null>(null);

  const [chkNagle, setChkNagle] = useState(true);
  const [chkNicPower, setChkNicPower] = useState(true);
  const [chkQos46, setChkQos46] = useState(true);
  const [chkFlushDns, setChkFlushDns] = useState(true);
  const [copiedCmd, setCopiedCmd] = useState(false);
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
    if (chkQos46) {
      parts.push(`Set-ItemProperty "HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" -Name "NetworkThrottlingIndex" -Value 0xffffffff -Type DWord`);
    }
    if (chkFlushDns) parts.push(`ipconfig /flushdns`);

    navigator.clipboard.writeText(parts.join('\n'));
    setCopiedCmd(true);
    onLog('[Network] Скопирован безопасный PowerShell-пакет сетевых твиков (без перезагрузки и без winsock reset).');
    setTimeout(() => setCopiedCmd(false), 2000);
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
      </div>

      {/* DNS Switcher & Safe Network Tweaks */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        {/* Fast DNS Switcher */}
        <div className="lg:col-span-5 glass-panel rounded-2xl p-5 space-y-3">
          <div>
            <h3 className="text-sm font-bold text-slate-100">Быстрый переключатель DNS</h3>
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
              className={`w-full p-3 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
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
              className={`w-full p-3 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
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
              className={`w-full p-3 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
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
        <div className="lg:col-span-7 glass-panel rounded-2xl p-5 flex flex-col justify-between space-y-4">
          <div className="space-y-2.5">
            <div className="flex items-center justify-between gap-2">
              <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
                <ShieldCheck className="w-4 h-4 text-[#10B981]" />
                <span>Безопасные сетевые твики (без перезагрузки ПК)</span>
              </h3>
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
                <span>Включить игровой приоритет QoS DSCP 46 для cs2.exe и убрать NetworkThrottlingIndex</span>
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
          </div>

          <div className="space-y-2.5 pt-2 border-t border-white/10">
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
              className="w-full py-3 px-4 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-lg shadow-[#10B981]/20"
            >
              <Zap className="w-4 h-4" />
              <span>
                {networkTweaksApplied
                  ? '✓ Безопасные твики применены — обновить замер ПОСЛЕ'
                  : 'Применить сетевые твики и замерить ПОСЛЕ'}
              </span>
            </button>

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
                      navigator.clipboard.writeText(buildEmergencyWinsockResetPowerShell());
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
    </div>
  );
};
