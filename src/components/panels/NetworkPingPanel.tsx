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

  // Capture initial completed probe result as "ДО" baseline automatically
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
        `Get-ChildItem "HKLM:\\SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces" | ForEach-Object { Set-ItemProperty $_.PSPath -Name TCPNoDelay -Value 1 -Type DWord -ErrorAction SilentlyContinue; Set-ItemProperty $_.PSPath -Name TcpAckFrequency -Value 1 -Type DWord -ErrorAction SilentlyContinue }`
      );
    }
    if (chkNicPower) {
      parts.push(`Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | Disable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue`);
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
      <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <Globe className="w-4.5 h-4.5 text-sky-400" />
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
              className="px-3 py-1.5 rounded-lg bg-[#1a202d] hover:bg-[#232b3d] text-slate-200 border border-[#2c3549] text-xs font-semibold cursor-pointer disabled:opacity-50"
            >
              Замер ДО
            </button>
            <button
              onClick={onRetestNetwork}
              disabled={network.isTesting}
              className="px-3.5 py-1.5 rounded-lg bg-sky-500 hover:bg-sky-400 text-slate-950 text-xs font-bold flex items-center gap-1.5 cursor-pointer disabled:opacity-50"
            >
              <RotateCw className={`w-3.5 h-3.5 ${network.isTesting ? 'animate-spin' : ''}`} />
              <span>{network.isTesting ? 'Замер 15 зондов...' : 'Замер ПОСЛЕ'}</span>
            </button>
          </div>
        </div>

        {/* Before vs After Cards */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
          <div className="p-4 rounded-xl bg-[#0d1017] border border-[#22293a] space-y-2.5">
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

          <div className="p-4 rounded-xl bg-[#0d1017] border border-emerald-500/40 space-y-2.5">
            <div className="flex items-center justify-between">
              <span className="text-xs font-bold text-emerald-400 uppercase font-mono">
                Текущий замер / После
              </span>
              {pingDelta !== null && (
                <span className="text-[11px] font-mono text-emerald-300 tabular-nums">
                  {pingDelta >= 0 ? `-${pingDelta} ms` : `+${Math.abs(pingDelta)} ms`} · Jitter{' '}
                  {jitterDelta !== null && jitterDelta >= 0 ? `-${jitterDelta} ms` : ''}
                </span>
              )}
            </div>
            <div className="grid grid-cols-3 gap-2 font-mono tabular-nums">
              <div>
                <span className="text-[10px] text-slate-500 block">ПИНГ</span>
                <span className="text-lg font-bold text-slate-100">
                  {network.statusRating === 'untested' ? '--' : `${network.avgPing} ms`}
                </span>
              </div>
              <div>
                <span className="text-[10px] text-slate-500 block">JITTER</span>
                <span
                  className={`text-lg font-bold ${
                    network.jitter <= 3.5 ? 'text-emerald-400' : 'text-amber-400'
                  }`}
                >
                  {network.statusRating === 'untested' ? '--' : `±${network.jitter} ms`}
                </span>
              </div>
              <div>
                <span className="text-[10px] text-slate-500 block">ПОТЕРИ</span>
                <span
                  className={`text-lg font-bold ${
                    network.packetLossPercent === 0 ? 'text-emerald-400' : 'text-rose-400'
                  }`}
                >
                  {network.statusRating === 'untested' ? '--' : `${network.packetLossPercent.toFixed(1)}%`}
                </span>
              </div>
            </div>
          </div>
        </div>

        {/* 15-Probe Sparkline */}
        <div className="bg-[#0a0c11] p-2.5 rounded-lg border border-[#1b212e]">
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
                            : 'bg-emerald-400'
                      }`}
                    />
                  </div>
                );
              })
            )}
          </div>
        </div>
      </div>

      {/* DNS Switcher & Safe Network Tweaks (Without Winsock Reset) */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        {/* Fast DNS Switcher (5 cols) */}
        <div className="lg:col-span-5 bg-[#12151d] border border-[#1f2533] rounded-xl p-5 space-y-3">
          <div>
            <h3 className="text-sm font-bold text-slate-100">Быстрый переключатель DNS</h3>
            <p className="text-xs text-sky-400 font-mono mt-0.5">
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
              className={`w-full p-3 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
                activeDnsPreset === 'cloudflare'
                  ? 'bg-sky-500/15 text-slate-100 border-sky-400'
                  : 'bg-[#0d1017] text-slate-300 border-[#22293a] hover:bg-[#151a26]'
              }`}
            >
              <span>⚡ Cloudflare DNS (1.1.1.1 / 1.0.0.1)</span>
              {activeDnsPreset === 'cloudflare' && <Check className="w-4 h-4 text-sky-400" />}
            </button>

            <button
              onClick={() => onSwitchDns('google')}
              className={`w-full p-3 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
                activeDnsPreset === 'google'
                  ? 'bg-sky-500/15 text-slate-100 border-sky-400'
                  : 'bg-[#0d1017] text-slate-300 border-[#22293a] hover:bg-[#151a26]'
              }`}
            >
              <span>🌐 Google Public DNS (8.8.8.8 / 8.8.4.4)</span>
              {activeDnsPreset === 'google' && <Check className="w-4 h-4 text-sky-400" />}
            </button>

            <button
              onClick={() => onSwitchDns('auto')}
              className={`w-full p-3 rounded-xl text-left text-xs font-bold transition-all cursor-pointer border flex items-center justify-between ${
                activeDnsPreset === 'auto'
                  ? 'bg-sky-500/15 text-slate-100 border-sky-400'
                  : 'bg-[#0d1017] text-slate-300 border-[#22293a] hover:bg-[#151a26]'
              }`}
            >
              <span>🔄 Автоматически (DHCP провайдера)</span>
              {activeDnsPreset === 'auto' && <Check className="w-4 h-4 text-sky-400" />}
            </button>
          </div>
        </div>

        {/* TCPNoDelay, NIC Power, QoS DSCP 46, FlushDNS + Separate Emergency Winsock Reset */}
        <div className="lg:col-span-7 bg-[#12151d] border border-[#1f2533] rounded-xl p-5 flex flex-col justify-between space-y-4">
          <div className="space-y-2.5">
            <div className="flex items-center justify-between">
              <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
                <ShieldCheck className="w-4 h-4 text-emerald-400" />
                <span>Безопасные сетевые твики (без перезагрузки ПК)</span>
              </h3>
              <button
                onClick={handleCopyFullNetScript}
                className="px-2.5 py-1 rounded-lg bg-[#161c28] hover:bg-[#1f283a] text-slate-300 border border-[#273147] text-[11px] font-mono flex items-center gap-1 cursor-pointer"
              >
                {copiedCmd ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
                <span>{copiedCmd ? 'Скопировано' : 'Копировать PS1'}</span>
              </button>
            </div>

            <div className="space-y-2 text-xs">
              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={chkNagle}
                  onChange={(e) => setChkNagle(e.target.checked)}
                  className="rounded accent-emerald-500"
                />
                <span>
                  Отключить алгоритм Нейгла (<code className="text-emerald-300 font-mono">TCPNoDelay=1</code>,{' '}
                  <code className="text-emerald-300 font-mono">TcpAckFrequency=1</code>)
                </span>
              </label>

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={chkNicPower}
                  onChange={(e) => setChkNicPower(e.target.checked)}
                  className="rounded accent-emerald-500"
                />
                <span>Запретить энергосбережение сетевой карты (убирает скачки пинга и отвалы)</span>
              </label>

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={chkQos46}
                  onChange={(e) => setChkQos46(e.target.checked)}
                  className="rounded accent-emerald-500"
                />
                <span>Включить игровой приоритет QoS DSCP 46 для cs2.exe и убрать NetworkThrottlingIndex</span>
              </label>

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={chkFlushDns}
                  onChange={(e) => setChkFlushDns(e.target.checked)}
                  className="rounded accent-emerald-500"
                />
                <span>Очистить кэш DNS (<code className="text-sky-300 font-mono">ipconfig /flushdns</code>)</span>
              </label>
            </div>
          </div>

          <div className="space-y-2.5 pt-2 border-t border-[#1e2330]">
            <button
              onClick={() =>
                onApplyNetworkTweaks({
                  nagle: chkNagle,
                  nicPower: chkNicPower,
                  qos46: chkQos46,
                  flushDns: chkFlushDns,
                })
              }
              className="w-full py-3 px-4 rounded-xl bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-sm"
            >
              <Zap className="w-4 h-4" />
              <span>
                {networkTweaksApplied
                  ? '✓ Безопасные твики применены — обновить замер ПОСЛЕ'
                  : 'Применить сетевые твики и замерить ПОСЛЕ'}
              </span>
            </button>

            {/* Separate Red Emergency Winsock Reset */}
            {!confirmWinsockOpen ? (
              <button
                onClick={() => setConfirmWinsockOpen(true)}
                className="w-full py-2 px-3 rounded-xl bg-[#251317] hover:bg-[#331920] text-rose-300 border border-rose-500/40 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer"
              >
                <AlertTriangle className="w-3.5 h-3.5 text-rose-400" />
                <span>⚠ Аварийный сброс сети (netsh winsock reset — требует перезагрузки)</span>
              </button>
            ) : (
              <div className="p-3 rounded-xl bg-rose-950/30 border border-rose-500/50 space-y-2 text-xs">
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
                    className="px-3 py-1.5 rounded-lg bg-[#1a202c] hover:bg-[#232b3b] text-slate-300 cursor-pointer"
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
