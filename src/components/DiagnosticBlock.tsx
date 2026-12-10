import React, { useState, useRef } from 'react';
import {
  HardwareSpecs,
  NetworkHealth,
  FrameBenchmarkResult,
  MousePollingResult,
} from '../types';
import { computeMousePollingStats } from '../services/systemDetector';
import {
  Cpu,
  HardDrive,
  Wifi,
  Network,
  Activity,
  RotateCw,
  AlertTriangle,
  CheckCircle2,
  Upload,
  Gauge,
  Shield,
  Mouse,
  RotateCcw,
  Rocket,
  Save,
} from 'lucide-react';

interface DiagnosticBlockProps {
  specs: HardwareSpecs;
  network: NetworkHealth;
  frameBenchmark: FrameBenchmarkResult | null;
  isBenchmarkingFrames: boolean;
  mousePolling: MousePollingResult | null;
  onMousePollingComplete: (res: MousePollingResult) => void;
  onRunFrameBenchmark: () => void;
  onRetestNetwork: () => void;
  onOpenImportModal: () => void;
  onResetWindowsReport?: () => void;
  onBoostPc?: () => void;
  onSaveAndExit?: () => void;
  isOptimized: boolean;
  readinessScore: number;
}

export const DiagnosticBlock: React.FC<DiagnosticBlockProps> = ({
  specs,
  network,
  frameBenchmark,
  isBenchmarkingFrames,
  mousePolling,
  onMousePollingComplete,
  onRunFrameBenchmark,
  onRetestNetwork,
  onOpenImportModal,
  onResetWindowsReport,
  onBoostPc,
  onSaveAndExit,
  isOptimized,
  readinessScore,
}) => {
  const predictedScore = Math.min(98, readinessScore + 18);
  const displayScore = isOptimized ? predictedScore : readinessScore;

  const [isTestingMouse, setIsTestingMouse] = useState(false);
  const [liveMouseSamples, setLiveMouseSamples] = useState(0);
  const mouseTimestampsRef = useRef<number[]>([]);
  const mouseTimerRef = useRef<number | null>(null);

  const startMouseTest = () => {
    mouseTimestampsRef.current = [];
    setLiveMouseSamples(0);
    setIsTestingMouse(true);

    if (mouseTimerRef.current) window.clearTimeout(mouseTimerRef.current);
    mouseTimerRef.current = window.setTimeout(() => {
      setIsTestingMouse(false);
      const result = computeMousePollingStats(mouseTimestampsRef.current);
      if (result) {
        onMousePollingComplete(result);
      }
    }, 2000);
  };

  const handlePointerMove = (e: React.PointerEvent<HTMLDivElement>) => {
    if (!isTestingMouse) return;
    const nativeEv = e.nativeEvent as PointerEvent & {
      getCoalescedEvents?: () => PointerEvent[];
    };
    const coalesced =
      typeof nativeEv.getCoalescedEvents === 'function'
        ? nativeEv.getCoalescedEvents()
        : [nativeEv];

    for (const ev of coalesced) {
      mouseTimestampsRef.current.push(ev.timeStamp || performance.now());
    }
    setLiveMouseSamples(mouseTimestampsRef.current.length);
  };

  const diskFreeLow =
    specs.systemDriveFreeGb !== null &&
    specs.systemDriveFreeGb !== undefined &&
    specs.systemDriveFreeGb < 25;

  return (
    <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 shadow-lg">
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 items-stretch">
        {/* Sub-column 1: Hardware & BIOS Configuration (5 cols) */}
        <div className="lg:col-span-5 flex flex-col justify-between pr-0 lg:pr-4 lg:border-r lg:border-[#1e2330]">
          <div>
            <div className="flex items-center justify-between mb-3 gap-2">
              <div>
                <span className="text-[11px] font-bold tracking-wider text-slate-400 uppercase font-mono block">
                  1. Конфигурация ПК и BIOS
                </span>
                <span className="text-[10px] text-slate-500 font-mono">
                  {specs.source === 'windows_report'
                    ? '✓ Источник: WMI / SMBIOS отчет (сохранен)'
                    : 'Источник: Browser WebGL API'}
                </span>
              </div>

              <div className="flex items-center gap-1.5 shrink-0">
                {specs.source === 'windows_report' && onResetWindowsReport && (
                  <button
                    onClick={onResetWindowsReport}
                    className="p-1.5 rounded-lg bg-[#161a24] hover:bg-[#1f2636] text-slate-400 hover:text-slate-200 border border-[#242c3e] transition-colors cursor-pointer"
                    title="Сбросить сохраненный WMI-отчет"
                  >
                    <RotateCcw className="w-3 h-3" />
                  </button>
                )}
                <button
                  onClick={onOpenImportModal}
                  className="flex items-center gap-1.5 text-[11px] font-semibold bg-[#1a202d] hover:bg-[#232b3d] text-amber-400 px-2.5 py-1 rounded-lg border border-amber-500/30 transition-colors cursor-pointer whitespace-nowrap"
                  title="Загрузить точные данные CPU, RAM, BIOS и драйверов с вашего Windows ПК"
                >
                  <Upload className="w-3 h-3" />
                  <span>Считать WMI / BIOS</span>
                </button>
              </div>
            </div>

            <div className="space-y-2 text-xs">
              {/* CPU */}
              <div className="flex items-center justify-between p-2 rounded-lg bg-[#161a24] border border-[#202737] gap-2">
                <div className="flex items-center gap-2 min-w-0">
                  <Cpu className="w-4 h-4 text-amber-400 shrink-0" />
                  <span className="text-slate-400 shrink-0">CPU:</span>
                  <span className="text-slate-100 font-medium truncate" title={specs.cpu}>
                    {specs.cpu}
                  </span>
                </div>
                <span className="text-slate-400 text-[11px] font-mono shrink-0 tabular-nums">
                  {specs.cpuCores} потоков
                </span>
              </div>

              {/* GPU */}
              <div className="flex items-center justify-between p-2 rounded-lg bg-[#161a24] border border-[#202737] gap-2">
                <div className="flex items-center gap-2 min-w-0">
                  <Activity className="w-4 h-4 text-emerald-400 shrink-0" />
                  <span className="text-slate-400 shrink-0">GPU:</span>
                  <span className="text-slate-100 font-medium truncate" title={specs.gpu}>
                    {specs.gpu}
                  </span>
                </div>
                <span className="text-slate-400 text-[11px] font-mono shrink-0 tabular-nums">
                  {specs.vram}
                </span>
              </div>

              {/* RAM & XMP */}
              <div className="flex items-center justify-between p-2 rounded-lg bg-[#161a24] border border-[#202737] gap-2">
                <div className="flex items-center gap-2 min-w-0">
                  <HardDrive className="w-4 h-4 text-cyan-400 shrink-0" />
                  <span className="text-slate-400 shrink-0">RAM:</span>
                  <span className="text-slate-100 font-medium truncate">
                    {specs.ramTotalGb ? `${specs.ramTotalGb} GB (${specs.ramType})` : specs.ramType}
                  </span>
                </div>
                <span
                  className={`text-[11px] font-mono shrink-0 tabular-nums ${
                    specs.bios.xmpExpoStatus === 'Disabled (JEDEC Base)' ? 'text-amber-400' : 'text-slate-400'
                  }`}
                >
                  {specs.ramSpeedMhz ? `${specs.ramSpeedMhz} MHz` : 'WMI'}
                </span>
              </div>

              {/* BIOS / Motherboard + OS Gaming Flags */}
              <div className="p-2 rounded-lg bg-[#161a24] border border-[#202737] space-y-1">
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2 min-w-0">
                    <Shield className="w-4 h-4 text-indigo-400 shrink-0" />
                    <span className="text-slate-400 shrink-0">BIOS:</span>
                    <span
                      className="text-slate-100 font-medium truncate"
                      title={`${specs.bios.motherboardVendor} ${specs.bios.motherboardModel}`}
                    >
                      {specs.bios.motherboardModel
                        ? `${specs.bios.motherboardVendor} ${specs.bios.motherboardModel}`
                        : specs.bios.manufacturer}
                    </span>
                  </div>
                  <span className="text-[10px] font-mono text-slate-400 shrink-0">
                    {specs.bios.version}
                  </span>
                </div>
                {specs.source === 'windows_report' && (
                  <div className="flex flex-wrap items-center gap-x-2 gap-y-0.5 text-[10px] font-mono text-slate-400 pt-0.5">
                    <span>{specs.bios.bootMode}</span>
                    <span>·</span>
                    <span className={specs.bios.xmpExpoStatus === 'Active' ? 'text-emerald-400' : 'text-amber-400'}>
                      XMP/EXPO: {specs.bios.xmpExpoStatus === 'Active' ? 'On' : 'JEDEC'}
                    </span>
                    <span>·</span>
                    <span className={specs.bios.secureBootEnabled ? 'text-emerald-400' : 'text-amber-400'}>
                      SecBoot: {specs.bios.secureBootEnabled ? 'On' : 'Off'}
                    </span>
                    {specs.gameDvrEnabled !== null && specs.gameDvrEnabled !== undefined && (
                      <>
                        <span>·</span>
                        <span className={specs.gameDvrEnabled ? 'text-amber-400' : 'text-emerald-400'}>
                          GameDVR: {specs.gameDvrEnabled ? 'On (минус FPS)' : 'Off'}
                        </span>
                      </>
                    )}
                    {specs.systemDriveFreeGb !== null && specs.systemDriveFreeGb !== undefined && (
                      <>
                        <span>·</span>
                        <span className={diskFreeLow ? 'text-rose-400' : 'text-slate-400'}>
                          SSD C: {specs.systemDriveFreeGb} GB своб.
                        </span>
                      </>
                    )}
                  </div>
                )}
              </div>

              {/* Network Adapter */}
              <div
                className={`p-2 rounded-lg border transition-all ${
                  specs.networkType === 'Wi-Fi'
                    ? 'bg-amber-950/20 border-amber-500/30'
                    : 'bg-[#161a24] border-[#202737]'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2 min-w-0">
                    {specs.networkType === 'Wi-Fi' ? (
                      <Wifi className="w-4 h-4 text-amber-400 shrink-0" />
                    ) : (
                      <Network className="w-4 h-4 text-emerald-400 shrink-0" />
                    )}
                    <span className="text-slate-400 shrink-0">Сеть:</span>
                    <span className={`font-semibold shrink-0 ${specs.networkType === 'Wi-Fi' ? 'text-amber-300' : 'text-emerald-400'}`}>
                      {specs.networkType}
                    </span>
                    <span className="text-slate-400 text-[11px] truncate" title={specs.networkAdapterName}>
                      ({specs.networkAdapterName})
                    </span>
                  </div>
                </div>
                {specs.networkWarning && (
                  <div className="mt-1.5 flex items-start gap-1.5 text-[10px] text-amber-300/90 leading-tight">
                    <AlertTriangle className="w-3 h-3 text-amber-400 shrink-0 mt-0.5" />
                    <span>{specs.networkWarning}</span>
                  </div>
                )}
              </div>
            </div>
          </div>
        </div>

        {/* Sub-column 2: Real Network Jitter Test, Frame-Time & Mouse Hz (4 cols) */}
        <div className="lg:col-span-4 flex flex-col justify-between pr-0 lg:pr-4 lg:border-r lg:border-[#1e2330]">
          <div>
            <div className="flex items-center justify-between mb-3">
              <div>
                <span className="text-[11px] font-bold tracking-wider text-slate-400 uppercase font-mono">
                  Живой тест сети (15 зондов)
                </span>
                <span className="block text-[10px] text-slate-400">
                  Реальный замер RTT, Jitter и потери пакетов
                </span>
              </div>
              <button
                onClick={onRetestNetwork}
                disabled={network.isTesting}
                className="flex items-center gap-1 text-[11px] bg-[#1a202d] text-amber-400 hover:bg-[#232b3d] px-2.5 py-1 rounded border border-[#2d374d] transition-all disabled:opacity-50 cursor-pointer font-mono whitespace-nowrap"
              >
                <RotateCw className={`w-3 h-3 ${network.isTesting ? 'animate-spin' : ''}`} />
                <span>{network.isTesting ? 'Замер...' : 'Тест сети'}</span>
              </button>
            </div>

            {/* 3 Telemetry Metrics */}
            <div className="grid grid-cols-3 gap-2 mb-2.5">
              <div className="bg-[#161a24] p-2 rounded-lg border border-[#202737] text-center">
                <span className="text-[10px] text-slate-400 block font-mono">ПИНГ</span>
                <span className="text-base font-bold text-slate-100 font-mono tabular-nums">
                  {network.statusRating === 'untested' ? '--' : network.avgPing}
                  <span className="text-[10px] font-normal text-slate-400 ml-0.5">ms</span>
                </span>
              </div>

              <div className="bg-[#161a24] p-2 rounded-lg border border-[#202737] text-center">
                <span className="text-[10px] text-slate-400 block font-mono">JITTER</span>
                <span
                  className={`text-base font-bold font-mono tabular-nums ${
                    network.statusRating === 'untested'
                      ? 'text-slate-400'
                      : network.jitter <= 3.5
                        ? 'text-emerald-400'
                        : network.jitter <= 8.0
                          ? 'text-amber-400'
                          : 'text-rose-400'
                  }`}
                >
                  {network.statusRating === 'untested' ? '--' : `±${network.jitter}`}
                  <span className="text-[10px] font-normal text-slate-400 ml-0.5">ms</span>
                </span>
              </div>

              <div className="bg-[#161a24] p-2 rounded-lg border border-[#202737] text-center">
                <span className="text-[10px] text-slate-400 block font-mono">ПОТЕРЯ</span>
                <span
                  className={`text-base font-bold font-mono tabular-nums ${
                    network.packetLossPercent === 0 ? 'text-emerald-400' : 'text-rose-400'
                  }`}
                >
                  {network.statusRating === 'untested' ? '--' : `${network.packetLossPercent.toFixed(1)}%`}
                </span>
              </div>
            </div>

            {/* 15-Probe Visual Latency Spark Bars */}
            <div className="bg-[#0e1118] p-2 rounded-lg border border-[#1b212e] mb-2.5">
              <div className="flex items-end justify-between h-8 gap-0.5">
                {network.probes.length === 0 ? (
                  <div className="w-full text-center text-[10px] text-slate-500 font-mono self-center">
                    Выполняется замер 15 пакетов...
                  </div>
                ) : (
                  network.probes.map((probe, i) => {
                    const maxH = 30;
                    const maxSeen = Math.max(40, ...network.probes.map((p) => p.latencyMs));
                    const height = probe.lost
                      ? maxH
                      : Math.max(5, Math.min(maxH, (probe.latencyMs / maxSeen) * maxH));
                    return (
                      <div key={i} className="flex-1 flex flex-col justify-end items-center group relative">
                        <div
                          style={{ height: `${height}px` }}
                          className={`w-full rounded-t-xs transition-all ${
                            probe.lost
                              ? 'bg-rose-500'
                              : probe.latencyMs > network.avgPing + 5
                                ? 'bg-amber-400'
                                : 'bg-emerald-400'
                          }`}
                        />
                        <div className="opacity-0 group-hover:opacity-100 pointer-events-none absolute bottom-9 z-20 bg-slate-900 text-slate-200 text-[10px] px-1.5 py-0.5 rounded shadow whitespace-nowrap font-mono border border-slate-700">
                          #{probe.id}: {probe.lost ? 'ПОТЕРЯН' : `${probe.latencyMs}ms`}
                        </div>
                      </div>
                    );
                  })
                )}
              </div>
              <div className="flex justify-between items-center text-[9px] text-slate-400 mt-1 font-mono">
                <span>Пакет #1</span>
                <span>{network.selectedServer}</span>
                <span>Пакет #{network.probesCompleted || 15}</span>
              </div>
            </div>

            {/* Real Frame-Pacing & Mouse Polling Micro-Benchmarks */}
            <div className="space-y-2">
              <div className="p-2 rounded-lg bg-[#161a24] border border-[#202737] flex items-center justify-between gap-2">
                <div className="min-w-0">
                  <div className="flex items-center gap-1.5 text-[11px] font-semibold text-slate-200">
                    <Gauge className="w-3.5 h-3.5 text-amber-400 shrink-0" />
                    <span>Экран &amp; Frame-Time</span>
                  </div>
                  <div className="text-[10px] text-slate-400 font-mono truncate mt-0.5 tabular-nums">
                    {frameBenchmark
                      ? `${frameBenchmark.measuredHz}Hz · 1% Low: ${frameBenchmark.low1PercentFps} FPS (пик ${frameBenchmark.maxFrameTimeMs}ms)`
                      : 'Замер кадровой стабильности (1.5 сек)'}
                  </div>
                </div>
                <button
                  onClick={onRunFrameBenchmark}
                  disabled={isBenchmarkingFrames}
                  className="text-[10px] font-mono bg-[#1f2636] hover:bg-[#293247] text-slate-200 px-2.5 py-1 rounded border border-[#2f3a52] transition-colors cursor-pointer shrink-0 disabled:opacity-50 whitespace-nowrap"
                >
                  {isBenchmarkingFrames ? 'Замер...' : 'Тест Hz'}
                </button>
              </div>

              {/* Mouse Polling Rate (Hz) real coalesced pointer test */}
              <div
                onPointerMove={handlePointerMove}
                className={`p-2 rounded-lg border transition-colors ${
                  isTestingMouse
                    ? 'bg-amber-950/25 border-amber-500/50 cursor-crosshair select-none'
                    : 'bg-[#161a24] border-[#202737]'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <div className="min-w-0">
                    <div className="flex items-center gap-1.5 text-[11px] font-semibold text-slate-200">
                      <Mouse className="w-3.5 h-3.5 text-cyan-400 shrink-0" />
                      <span>Опрос мыши (Polling Hz)</span>
                    </div>
                    <div className="text-[10px] text-slate-400 font-mono truncate mt-0.5 tabular-nums">
                      {isTestingMouse
                        ? `Двигайте мышью по этому блоку... (${liveMouseSamples} тиков)`
                        : mousePolling
                          ? `${mousePolling.measuredHz} Hz (стабильность ${mousePolling.stabilityPercent}% · ${mousePolling.avgIntervalMs}ms)`
                          : 'Реальный замер 125–8000 Hz по PointerEvents'}
                    </div>
                  </div>
                  <button
                    onClick={startMouseTest}
                    disabled={isTestingMouse}
                    className="text-[10px] font-mono bg-[#1f2636] hover:bg-[#293247] text-cyan-300 px-2.5 py-1 rounded border border-[#2f3a52] transition-colors cursor-pointer shrink-0 disabled:opacity-50 whitespace-nowrap"
                  >
                    {isTestingMouse ? 'Водите...' : 'Тест мыши'}
                  </button>
                </div>
              </div>
            </div>
          </div>
        </div>

        {/* Sub-column 3: CS2 Readiness Index (3 cols) */}
        <div className="lg:col-span-3 flex flex-col items-center justify-center text-center">
          <span className="text-[11px] font-bold tracking-wider text-slate-400 uppercase font-mono mb-2">
            Индекс готовности к CS2
          </span>

          <div className="relative w-28 h-28 flex items-center justify-center my-1">
            <svg className="w-full h-full transform -rotate-90" viewBox="0 0 100 100">
              <circle cx="50" cy="50" r="40" stroke="#1b212f" strokeWidth="8" fill="none" />
              <circle
                cx="50"
                cy="50"
                r="40"
                stroke={isOptimized || displayScore >= 80 ? '#10b981' : '#f59e0b'}
                strokeWidth="8"
                strokeDasharray="251.2"
                strokeDashoffset={251.2 - (251.2 * displayScore) / 100}
                strokeLinecap="round"
                fill="none"
                className="transition-all duration-700 ease-out"
              />
            </svg>
            <div className="absolute inset-0 flex flex-col items-center justify-center">
              <span
                className={`text-2xl font-black font-mono tracking-tight tabular-nums ${
                  isOptimized || displayScore >= 80 ? 'text-emerald-400' : 'text-amber-400'
                }`}
              >
                {displayScore}%
              </span>
              <span className="text-[9px] text-slate-400 uppercase font-mono tracking-wider">
                {isOptimized ? 'ОПТИМИЗИРОВАН' : displayScore >= 80 ? 'НОРМА' : 'НУЖЕН ТВИК'}
              </span>
            </div>
          </div>

          <div className="mt-2 text-center w-full max-w-[260px]">
            {isOptimized ? (
              <>
                <span className="text-[11px] font-semibold text-emerald-400 flex items-center justify-center gap-1 mb-1.5">
                  <CheckCircle2 className="w-3.5 h-3.5" />
                  Буст-профиль применён
                </span>
                {onSaveAndExit && (
                  <button
                    onClick={onSaveAndExit}
                    className="w-full py-2.5 px-3.5 rounded-lg bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-1.5 transition-all cursor-pointer shadow-md border border-emerald-300"
                    title="Сохраняет все настройки для этого ПК и полностью выгружает программу (0% нагрузки)"
                  >
                    <Save className="w-4 h-4" />
                    <span>Сохранить и выйти</span>
                  </button>
                )}
              </>
            ) : (
              <>
                <span className="text-[11px] font-semibold text-emerald-400 block mb-1.5">
                  После буста будет: {predictedScore}%
                </span>
                <div className="flex items-center gap-1.5">
                  {onBoostPc && (
                    <button
                      onClick={onBoostPc}
                      className="flex-1 py-1.5 px-2.5 rounded-lg bg-amber-500 hover:bg-amber-400 text-slate-950 font-bold text-[11px] flex items-center justify-center gap-1 transition-all cursor-pointer shadow-sm whitespace-nowrap"
                      title="Запустить автоматический буст и подготовку настроек ускорения CS2"
                    >
                      <Rocket className="w-3.5 h-3.5 shrink-0" />
                      <span>БУСТ → {predictedScore}%</span>
                    </button>
                  )}
                  {onSaveAndExit && (
                    <button
                      onClick={onSaveAndExit}
                      className="flex-[1.25] py-2.5 px-3 rounded-lg bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-1.5 transition-all cursor-pointer shadow-md border border-emerald-300 whitespace-nowrap"
                      title="Сохраняет все настройки для этого ПК и закрывает программу (0% нагрузки)"
                    >
                      <Save className="w-3.5 h-3.5 shrink-0" />
                      <span>Сохранить и выйти</span>
                    </button>
                  )}
                </div>
              </>
            )}
            <span className="block text-[10px] text-slate-400 mt-1">
              {specs.source === 'windows_report'
                ? 'Расчет по реальному WMI и BIOS'
                : 'Загрузите WMI для точного расчета BIOS'}
            </span>
          </div>
        </div>
      </div>
    </div>
  );
};

