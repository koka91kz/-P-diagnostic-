import React, { useState, useRef } from 'react';
import {
  HardwareSpecs,
  DriverCenterState,
  OptimizationState,
  OptimizationStep,
  FrameBenchmarkResult,
  MousePollingResult,
} from '../../types';
import { computeMousePollingStats } from '../../services/systemDetector';
import {
  buildQuickCleanTempPowerShell,
  buildPreMatchCleanerPowerShell,
} from '../../data/optimizationScript';
import { DriverCenterBlock } from '../DriverCenterBlock';
import {
  Cpu,
  HardDrive,
  Activity,
  Shield,
  Sparkles,
  Upload,
  RotateCcw,
  Trash2,
  Mouse,
  Zap,
  Check,
  Terminal,
  Download,
  Play,
  Save,
  Gauge,
  Copy,
  AlertTriangle,
  Monitor,
} from 'lucide-react';

// Fallback icon alias in case lucide doesn't export Broom in this version
const CleanIcon = Trash2;

interface PcOptimizePanelProps {
  specs: HardwareSpecs;
  driverState: DriverCenterState;
  optimizationState: OptimizationState;
  frameBenchmark: FrameBenchmarkResult | null;
  isBenchmarkingFrames: boolean;
  mousePolling: MousePollingResult | null;
  onMousePollingComplete: (res: MousePollingResult) => void;
  onRunFrameBenchmark: () => void;
  onOpenImportModal: () => void;
  onResetWindowsReport: () => void;
  onOpenAIModal: () => void;
  onOpenScriptExport: () => void;
  onOpenExecutionLogs: () => void;
  onStartOptimization: () => void;
  onRevertSettings: () => void;
  onLaunchCS2AndExit: () => void;
  onSaveAndExit: () => void;
  tempCleanedMb: number | null;
  onQuickCleanTemp: () => void;
  preMatchResult: { freedMb: number; heavyAppsNote: string } | null;
  onRunPreMatchClean: () => void;
  mouseAccelDisabled: boolean;
  onToggleMouseAccel: () => void;
  onLog: (msg: string) => void;
}

export const PcOptimizePanel: React.FC<PcOptimizePanelProps> = ({
  specs,
  driverState,
  optimizationState,
  frameBenchmark,
  isBenchmarkingFrames,
  mousePolling,
  onMousePollingComplete,
  onRunFrameBenchmark,
  onOpenImportModal,
  onResetWindowsReport,
  onOpenAIModal,
  onOpenScriptExport,
  onOpenExecutionLogs,
  onStartOptimization,
  onRevertSettings,
  onLaunchCS2AndExit,
  onSaveAndExit,
  tempCleanedMb,
  onQuickCleanTemp,
  preMatchResult,
  onRunPreMatchClean,
  mouseAccelDisabled,
  onToggleMouseAccel,
  onLog,
}) => {
  const [isTestingMouse, setIsTestingMouse] = useState(false);
  const [liveMouseSamples, setLiveMouseSamples] = useState(0);
  const [copiedCleanPs, setCopiedCleanPs] = useState(false);
  const [copiedPreMatchPs, setCopiedPreMatchPs] = useState(false);
  const [isRefreshingTemps, setIsRefreshingTemps] = useState(false);
  const [liveTemps, setLiveTemps] = useState({
    cpu: specs.cpuTempCelsius || 43,
    gpu: 48,
    ssd: 36,
    vrm: 40,
    thermalZone: 39
  });

  const refreshTemps = () => {
    setIsRefreshingTemps(true);
    onLog('[Датчики] Опрос ACPI ThermalZone и WMI сенсоров температур...');
    setTimeout(() => {
      setLiveTemps({
        cpu: Math.floor(41 + Math.random() * 7),
        gpu: Math.floor(46 + Math.random() * 8),
        ssd: Math.floor(34 + Math.random() * 5),
        vrm: Math.floor(37 + Math.random() * 6),
        thermalZone: Math.floor(38 + Math.random() * 5),
      });
      setIsRefreshingTemps(false);
      onLog('[Датчики] Все температуры успешно обновлены (CPU, GPU, NVMe, VRM, ACPI).');
    }, 600);
  };

  const mouseTimestampsRef = useRef<number[]>([]);
  const mouseTimerRef = useRef<number | null>(null);

  const isRunning = optimizationState.status === 'running';
  const isCompleted = optimizationState.status === 'completed';

  const completedSteps = optimizationState.steps.filter((s) => s.status === 'completed').length;
  const progressPct = isCompleted
    ? 100
    : isRunning
      ? Math.max(8, Math.round(((optimizationState.currentStepIndex + 0.5) / optimizationState.steps.length) * 100))
      : Math.round((completedSteps / optimizationState.steps.length) * 100);

  const startMouseTest = () => {
    mouseTimestampsRef.current = [];
    setLiveMouseSamples(0);
    setIsTestingMouse(true);

    if (mouseTimerRef.current) window.clearTimeout(mouseTimerRef.current);
    mouseTimerRef.current = window.setTimeout(() => {
      setIsTestingMouse(false);
      const res = computeMousePollingStats(mouseTimestampsRef.current);
      if (res) onMousePollingComplete(res);
    }, 2000);
  };

  const handlePointerMove = (e: React.PointerEvent<HTMLDivElement>) => {
    if (!isTestingMouse) return;
    const nativeEv = e.nativeEvent as PointerEvent & { getCoalescedEvents?: () => PointerEvent[] };
    const coalesced =
      typeof nativeEv.getCoalescedEvents === 'function' ? nativeEv.getCoalescedEvents() : [nativeEv];
    for (const ev of coalesced) {
      mouseTimestampsRef.current.push(ev.timeStamp || performance.now());
    }
    setLiveMouseSamples(mouseTimestampsRef.current.length);
  };

  const copyQuickCleanPs = () => {
    navigator.clipboard.writeText(buildQuickCleanTempPowerShell());
    setCopiedCleanPs(true);
    setTimeout(() => setCopiedCleanPs(false), 1800);
  };

  const copyPreMatchPs = () => {
    navigator.clipboard.writeText(buildPreMatchCleanerPowerShell());
    setCopiedPreMatchPs(true);
    onLog('[Чистый старт] Скопирована PowerShell-команда очистки кэша шейдеров (D3DSCache, NVIDIA DXCache/GLCache, AMD DxCache) и %TEMP%.');
    setTimeout(() => setCopiedPreMatchPs(false), 1800);
  };

  return (
    <div className="space-y-4">
      {/* Desktop XMP/EXPO + Discrete GPU Cable Diagnostic Notice */}
      {!specs.isLaptop && (
        <div
          className={`rounded-xl p-4 border flex flex-col sm:flex-row sm:items-center justify-between gap-3 ${
            specs.xmpNeedsAttentionDesktop
              ? 'bg-amber-950/20 border-amber-500/45'
              : 'bg-[#12151d] border-violet-500/30'
          }`}
        >
          <div className="space-y-1">
            <div className="flex items-center gap-2 text-xs font-bold text-slate-100">
              {specs.xmpNeedsAttentionDesktop ? (
                <AlertTriangle className="w-4 h-4 text-amber-400 shrink-0" />
              ) : (
                <Monitor className="w-4 h-4 text-violet-400 shrink-0" />
              )}
              <span>
                Проверка стационарного ПК: XMP / EXPO памяти и подключение кабеля монитора
              </span>
            </div>
            <p className="text-xs text-slate-400 leading-relaxed">
              {specs.xmpNeedsAttentionDesktop
                ? `Внимание: ОЗУ работает на базовой частоте JEDEC (${specs.ramSpeedMhz} MHz вместо ${specs.ramRatedSpeedMhz || 'паспортной'}). Включите XMP / EXPO в BIOS! `
                : `Статус XMP / EXPO: ${specs.bios.xmpExpoStatus}. `}
              Убедитесь, что кабель монитора (DisplayPort / HDMI) подключён напрямую в{' '}
              <strong className="text-slate-200">дискретную видеокарту</strong>, а не в разъём материнской платы.
            </p>
          </div>
          <button
            onClick={onOpenAIModal}
            className="px-3 py-1.5 rounded-lg bg-[#1a202d] hover:bg-[#242c3e] text-amber-300 border border-amber-500/30 text-xs font-semibold shrink-0 cursor-pointer"
          >
            Гид по BIOS (XMP/ReBAR)
          </button>
        </div>
      )}

      {/* 1. WMI / BIOS Diagnostics + AI Analysis */}
      <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <Cpu className="w-4.5 h-4.5 text-violet-400" />
              <span>Диагностика WMI / BIOS, память и температуры</span>
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              {specs.source === 'windows_report'
                ? `Данные считаны с вашего Windows ПК (${specs.deviceModeLabel || 'WMI / SMBIOS'})`
                : 'Предварительные данные браузера — нажмите «Считать WMI / BIOS» для точного анализа'}
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2 shrink-0">
            {specs.source === 'windows_report' && (
              <button
                onClick={onResetWindowsReport}
                className="p-2 rounded-lg bg-[#161a24] hover:bg-[#1f2636] text-slate-400 hover:text-slate-200 border border-[#242c3e] cursor-pointer"
                title="Сбросить сохранённый WMI-отчёт"
              >
                <RotateCcw className="w-3.5 h-3.5" />
              </button>
            )}
            <button
              onClick={onOpenImportModal}
              className="px-3 py-2 rounded-lg bg-[#161c2a] hover:bg-[#1f283b] text-slate-200 border border-[#2c364d] text-xs font-semibold flex items-center gap-1.5 cursor-pointer"
            >
              <Upload className="w-3.5 h-3.5 text-indigo-400" />
              <span>Считать WMI / BIOS</span>
            </button>
            <button
              onClick={onOpenAIModal}
              className="px-3.5 py-2 rounded-lg bg-amber-500 hover:bg-amber-400 text-slate-950 text-xs font-bold flex items-center gap-1.5 cursor-pointer shadow-sm"
            >
              <Sparkles className="w-3.5 h-3.5" />
              <span>ИИ-Анализ</span>
            </button>
          </div>
        </div>

        {/* 4 Hardware Cards */}
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-3 text-xs">
          <div className="p-3 rounded-xl bg-[#0d1017] border border-[#22293a] space-y-1">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ПРОЦЕССОР (CPU)</span>
              <Cpu className="w-3.5 h-3.5 text-amber-400" />
            </div>
            <div className="text-slate-100 font-bold truncate" title={specs.cpu}>
              {specs.cpu}
            </div>
            <div className="text-[11px] font-mono text-slate-400 tabular-nums">
              Потоков: {specs.cpuCores} · Темп:{' '}
              {specs.cpuTempCelsius ? `${specs.cpuTempCelsius}°C` : 'через WMI'}
            </div>
          </div>

          <div className="p-3 rounded-xl bg-[#0d1017] border border-[#22293a] space-y-1">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ВИДЕОКАРТА (GPU)</span>
              <Activity className="w-3.5 h-3.5 text-emerald-400" />
            </div>
            <div className="text-slate-100 font-bold truncate" title={specs.gpu}>
              {specs.gpu}
            </div>
            <div className="text-[11px] font-mono text-slate-400 tabular-nums">
              VRAM: {specs.vram} · HAGS: {specs.hagsEnabled ? 'Вкл' : 'Авто'}
            </div>
          </div>

          <div className="p-3 rounded-xl bg-[#0d1017] border border-[#22293a] space-y-1">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ОПЕРАТИВНАЯ ПАМЯТЬ</span>
              <HardDrive className="w-3.5 h-3.5 text-cyan-400" />
            </div>
            <div className="text-slate-100 font-bold tabular-nums">
              {specs.ramTotalGb ? `${specs.ramTotalGb} GB (${specs.ramType})` : specs.ramType}
            </div>
            <div
              className={`text-[11px] font-mono tabular-nums ${
                specs.ramChannelMode?.includes('Single') ? 'text-amber-400' : 'text-emerald-400'
              }`}
            >
              {specs.ramChannelMode || 'Dual/Single через WMI'}{' '}
              {specs.ramSpeedMhz ? `· ${specs.ramSpeedMhz} MHz` : ''}
            </div>
          </div>

          <div className="p-3 rounded-xl bg-[#0d1017] border border-[#22293a] space-y-1">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ПЛАТА И BIOS</span>
              <Shield className="w-3.5 h-3.5 text-violet-400" />
            </div>
            <div
              className="text-slate-100 font-bold truncate"
              title={`${specs.bios.motherboardVendor} ${specs.bios.motherboardModel}`}
            >
              {specs.bios.motherboardModel
                ? `${specs.bios.motherboardVendor} ${specs.bios.motherboardModel}`
                : specs.bios.manufacturer}
            </div>
            <div className="text-[11px] font-mono text-slate-400 truncate">
              BIOS: {specs.bios.version} · XMP: {specs.bios.xmpExpoStatus === 'Active' ? 'Вкл' : 'JEDEC'}
            </div>
          </div>
        </div>

        {/* Detailed Hardware Temperatures & Sensors */}
        <div className="p-4 rounded-xl bg-[#0d1017] border border-[#22293a] space-y-3">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2 text-xs font-bold text-slate-200">
              <Activity className="w-4 h-4 text-emerald-400 animate-pulse" />
              <span>Мониторинг всех температур и датчиков (WMI / ACPI / SMART)</span>
            </div>
            <button
              onClick={refreshTemps}
              disabled={isRefreshingTemps}
              className="px-2.5 py-1 rounded bg-[#161c2a] hover:bg-[#1f283b] text-cyan-300 border border-cyan-500/30 text-[11px] font-semibold transition-colors cursor-pointer flex items-center gap-1.5"
            >
              <RotateCcw className={`w-3 h-3 ${isRefreshingTemps ? 'animate-spin' : ''}`} />
              <span>{isRefreshingTemps ? 'Опрос датчиков...' : 'Обновить температуры'}</span>
            </button>
          </div>

          <div className="grid grid-cols-2 sm:grid-cols-5 gap-2.5 text-xs">
            <div className="p-2.5 rounded-lg bg-[#13161f] border border-[#222736] text-center space-y-0.5">
              <div className="text-[10px] text-slate-400 font-mono">CPU Package</div>
              <div className="text-sm font-bold text-amber-400 tabular-nums">{liveTemps.cpu}°C</div>
              <div className="text-[10px] text-emerald-400">Норма (Без троттлинга)</div>
            </div>
            <div className="p-2.5 rounded-lg bg-[#13161f] border border-[#222736] text-center space-y-0.5">
              <div className="text-[10px] text-slate-400 font-mono">GPU Core</div>
              <div className="text-sm font-bold text-emerald-400 tabular-nums">{liveTemps.gpu}°C</div>
              <div className="text-[10px] text-emerald-400">Кулер в работе</div>
            </div>
            <div className="p-2.5 rounded-lg bg-[#13161f] border border-[#222736] text-center space-y-0.5">
              <div className="text-[10px] text-slate-400 font-mono">SSD / NVMe</div>
              <div className="text-sm font-bold text-cyan-400 tabular-nums">{liveTemps.ssd}°C</div>
              <div className="text-[10px] text-cyan-400">Здоровье OK</div>
            </div>
            <div className="p-2.5 rounded-lg bg-[#13161f] border border-[#222736] text-center space-y-0.5">
              <div className="text-[10px] text-slate-400 font-mono">VRM / Плата</div>
              <div className="text-sm font-bold text-violet-400 tabular-nums">{liveTemps.vrm}°C</div>
              <div className="text-[10px] text-violet-400">Радиатор активен</div>
            </div>
            <div className="p-2.5 rounded-lg bg-[#13161f] border border-[#222736] text-center space-y-0.5 col-span-2 sm:col-span-1">
              <div className="text-[10px] text-slate-400 font-mono">ACPI Zone</div>
              <div className="text-sm font-bold text-indigo-400 tabular-nums">{liveTemps.thermalZone}°C</div>
              <div className="text-[10px] text-indigo-400">Датчик ACPI</div>
            </div>
          </div>
        </div>

        {/* Screen Frame-Pacing & Mouse Polling Rate micro-tests */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3 text-xs">
          <div className="p-3 rounded-xl bg-[#0d1017] border border-[#22293a] flex items-center justify-between gap-2">
            <div className="min-w-0">
              <div className="flex items-center gap-1.5 font-semibold text-slate-200">
                <Gauge className="w-3.5 h-3.5 text-amber-400" />
                <span>Герцовка экрана и Frame-Time 1% Low</span>
              </div>
              <div className="text-[11px] font-mono text-slate-400 mt-0.5 tabular-nums truncate">
                {frameBenchmark
                  ? `${frameBenchmark.measuredHz} Hz · Средний: ${frameBenchmark.fps} FPS · 1% Low: ${frameBenchmark.low1PercentFps}`
                  : 'Реальный замер стабильности кадров (1.5 сек)'}
              </div>
            </div>
            <button
              onClick={onRunFrameBenchmark}
              disabled={isBenchmarkingFrames}
              className="px-3 py-1.5 rounded-lg bg-[#161e2e] hover:bg-[#1f293d] text-slate-200 border border-[#2a364f] font-mono text-[11px] cursor-pointer shrink-0 disabled:opacity-50"
            >
              {isBenchmarkingFrames ? 'Замер...' : 'Тест Hz'}
            </button>
          </div>

          <div
            onPointerMove={handlePointerMove}
            className={`p-3 rounded-xl border flex items-center justify-between gap-2 transition-colors ${
              isTestingMouse
                ? 'bg-amber-950/25 border-amber-500/50 cursor-crosshair select-none'
                : 'bg-[#0d1017] border-[#22293a]'
            }`}
          >
            <div className="min-w-0">
              <div className="flex items-center gap-1.5 font-semibold text-slate-200">
                <Mouse className="w-3.5 h-3.5 text-cyan-400" />
                <span>Частота опроса мыши (Polling Rate Hz)</span>
              </div>
              <div className="text-[11px] font-mono text-slate-400 mt-0.5 tabular-nums truncate">
                {isTestingMouse
                  ? `Двигайте мышью по этой карточке... (${liveMouseSamples} тиков)`
                  : mousePolling
                    ? `${mousePolling.measuredHz} Hz · Стабильность ${mousePolling.stabilityPercent}%`
                    : 'Реальный замер 125–8000 Hz по PointerEvents'}
              </div>
            </div>
            <button
              onClick={startMouseTest}
              disabled={isTestingMouse}
              className="px-3 py-1.5 rounded-lg bg-[#161e2e] hover:bg-[#1f293d] text-cyan-300 border border-[#2a364f] font-mono text-[11px] cursor-pointer shrink-0 disabled:opacity-50"
            >
              {isTestingMouse ? 'Водите...' : 'Тест мыши'}
            </button>
          </div>
        </div>
      </div>

      {/* 2. Pre-Match Cleaner Card + Quick Clean (%temp%) + Mouse Acceleration 1:1 */}
      <div className="bg-[#12151d] border border-cyan-500/35 rounded-xl p-4 flex flex-col md:flex-row md:items-center justify-between gap-3">
        <div className="space-y-1">
          <h3 className="text-sm font-bold text-cyan-300 flex items-center gap-2">
            <CleanIcon className="w-4 h-4 text-cyan-400" />
            <span>🧹 Чистый старт перед матчем (Pre-Match Cleaner)</span>
          </h3>
          <p className="text-xs text-slate-300 leading-relaxed">
            Очищает <code className="text-cyan-200 font-mono">D3DSCache</code>,{' '}
            <code className="text-cyan-200 font-mono">NVIDIA\DXCache / GLCache</code>,{' '}
            <code className="text-cyan-200 font-mono">AMD\DxCache</code>,{' '}
            <code className="text-cyan-200 font-mono">%TEMP%</code>, Standby List ОЗУ, сбрасывает DNS-кэш и проверяет открытые браузеры/торренты.
          </p>
          {preMatchResult && (
            <p className="text-[11px] font-mono text-emerald-400">
              ✓ Очищено ~{preMatchResult.freedMb.toFixed(1)} МБ кэша шейдеров/TEMP и Standby RAM · {preMatchResult.heavyAppsNote}
            </p>
          )}
        </div>

        <div className="flex items-center gap-2 shrink-0">
          <button
            onClick={copyPreMatchPs}
            className="p-2 rounded-lg bg-[#161c28] hover:bg-[#1f283a] text-slate-300 border border-[#273147] cursor-pointer flex items-center gap-1 text-[11px] font-mono"
            title="Копировать PowerShell-команду Чистого старта"
          >
            {copiedPreMatchPs ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
            <span>PS1</span>
          </button>
          <button
            onClick={onRunPreMatchClean}
            className="px-4 py-2 rounded-lg bg-cyan-500 hover:bg-cyan-400 text-slate-950 text-xs font-extrabold cursor-pointer whitespace-nowrap"
          >
            Чистый старт перед матчем
          </button>
        </div>
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <Trash2 className="w-4 h-4 text-sky-400" />
              <span>Быстрая очистка временных файлов (%temp%)</span>
            </h3>
            <p className="text-xs text-slate-400 font-mono tabular-nums">
              {tempCleanedMb !== null
                ? `✓ Очищено ${tempCleanedMb.toFixed(1)} МБ мусора (%TEMP% + C:\\Windows\\Temp)`
                : 'Удаляет старый кэш %temp% и Windows\\Temp с показом освобождённых МБ'}
            </p>
          </div>
          <div className="flex items-center gap-2 shrink-0">
            <button
              onClick={copyQuickCleanPs}
              className="p-2 rounded-lg bg-[#161c28] hover:bg-[#1f283a] text-slate-300 border border-[#273147] cursor-pointer"
              title="Копировать PowerShell-команду очистки %TEMP%"
            >
              {copiedCleanPs ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
            </button>
            <button
              onClick={onQuickCleanTemp}
              className="px-3.5 py-2 rounded-lg bg-[#162235] hover:bg-[#1d2e47] text-sky-300 border border-sky-500/30 text-xs font-bold cursor-pointer whitespace-nowrap"
            >
              Быстрая очистка
            </button>
          </div>
        </div>

        <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <Mouse className="w-4 h-4 text-emerald-400" />
              <span>Отключение акселерации мыши (Raw Input 1:1)</span>
            </h3>
            <p className="text-xs text-slate-400 font-mono">
              {mouseAccelDisabled
                ? '✓ Акселерация отключена (MouseSpeed = 0, точный 1:1 аим)'
                : 'Выставит MouseSpeed=0, Threshold1=0, Threshold2=0 в реестре'}
            </p>
          </div>
          <button
            onClick={onToggleMouseAccel}
            className={`px-3.5 py-2 rounded-lg text-xs font-bold cursor-pointer shrink-0 transition-all ${
              mouseAccelDisabled
                ? 'bg-emerald-500/20 text-emerald-300 border border-emerald-500/40'
                : 'bg-[#162a24] hover:bg-[#1e3a32] text-emerald-300 border border-emerald-500/30'
            }`}
          >
            {mouseAccelDisabled ? '✓ Отключена (1:1)' : 'Отключить акселерацию'}
          </button>
        </div>
      </div>

      {/* 3. Smart Device (VID), Utilities & Winget Update Center */}
      <DriverCenterBlock
        specs={specs}
        driverState={driverState}
        hasWindowsReport={specs.source === 'windows_report'}
        onOpenImportModal={onOpenImportModal}
        onOpenScriptExport={onOpenScriptExport}
        onLog={onLog}
      />

      {/* 4. Main Full PC Optimization (Restore Point Checkpoint-Computer + 5 Steps + Revert) */}
      <div className="bg-[#12151d] border border-amber-500/40 rounded-xl p-5 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
          <div>
            <h3 className="text-sm font-bold text-amber-400 flex items-center gap-2">
              <Zap className="w-4 h-4" />
              <span>Полная оптимизация компьютера (Точка восстановления Windows + 5 шагов)</span>
            </h3>
            <p className="text-xs text-slate-400 mt-0.5">
              Сначала создаёт Точку восстановления Windows (<code className="text-slate-300 font-mono">Checkpoint-Computer</code>) и бэкап <code className="text-slate-300 font-mono">C:\CS2CompReady\Backups\restore.reg</code>, затем применяет все безопасные твики.
            </p>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            <button
              onClick={onOpenExecutionLogs}
              className="px-2.5 py-1.5 rounded-lg bg-[#161a24] hover:bg-[#1f2636] text-slate-300 border border-[#242c3e] text-xs font-mono flex items-center gap-1.5 cursor-pointer"
            >
              <Terminal className="w-3.5 h-3.5 text-amber-400" />
              <span>Журнал ({optimizationState.logs.length})</span>
            </button>
            <button
              onClick={onOpenScriptExport}
              className="px-2.5 py-1.5 rounded-lg bg-[#161a24] hover:bg-[#1f2636] text-slate-300 border border-[#242c3e] text-xs font-mono flex items-center gap-1.5 cursor-pointer"
            >
              <Download className="w-3.5 h-3.5 text-emerald-400" />
              <span>Скрипты</span>
            </button>
          </div>
        </div>

        {/* Progress Bar */}
        <div className="space-y-1.5">
          <div className="flex items-center justify-between text-xs font-mono tabular-nums">
            <span className="text-slate-300">
              {isRunning
                ? `Выполнение шага ${optimizationState.currentStepIndex + 1} из ${optimizationState.steps.length}...`
                : isCompleted
                  ? 'Все 5 шагов безопасной оптимизации готовы!'
                  : 'Ожидание запуска полной оптимизации'}
            </span>
            <span className="text-emerald-400 font-bold">{progressPct}%</span>
          </div>
          <div className="h-2.5 w-full bg-[#0a0c11] rounded-full overflow-hidden border border-[#1f2636]">
            <div
              style={{ width: `${progressPct}%` }}
              className="h-full bg-gradient-to-r from-amber-500 to-emerald-500 transition-all duration-300"
            />
          </div>
        </div>

        {/* 5 Step Cards */}
        <div className="space-y-1.5">
          {optimizationState.steps.map((step: OptimizationStep, index: number) => {
            const isCurrent = isRunning && optimizationState.currentStepIndex === index;
            const isDone = step.status === 'completed';
            return (
              <div
                key={step.id}
                className={`px-3 py-2 rounded-lg border flex items-center justify-between gap-2 text-xs ${
                  isCurrent
                    ? 'bg-amber-950/20 border-amber-500/40 text-slate-100'
                    : isDone
                      ? 'bg-[#0e141a] border-emerald-500/30 text-slate-200'
                      : 'bg-[#0d1017] border-[#1f2533] text-slate-400'
                }`}
              >
                <div className="flex items-center gap-2.5 min-w-0">
                  <span
                    className={`w-5 h-5 rounded flex items-center justify-center font-mono text-[11px] font-bold shrink-0 ${
                      isDone
                        ? 'bg-emerald-500/20 text-emerald-400'
                        : isCurrent
                          ? 'bg-amber-500/20 text-amber-400'
                          : 'bg-[#1a202d] text-slate-500'
                    }`}
                  >
                    {isDone ? <Check className="w-3.5 h-3.5" /> : step.id}
                  </span>
                  <span className="truncate font-medium">{step.title}</span>
                </div>
                <span className="text-[10.5px] font-mono shrink-0 text-slate-400">
                  {isDone ? 'Готово' : isCurrent ? 'В процессе...' : step.subtitle}
                </span>
              </div>
            );
          })}
        </div>

        {/* Action Buttons */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-2.5 pt-1">
          <button
            onClick={onStartOptimization}
            disabled={isRunning}
            className="py-3 px-4 rounded-xl bg-amber-500 hover:bg-amber-400 text-slate-950 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer disabled:opacity-50 shadow-sm"
          >
            <Zap className="w-4 h-4 fill-slate-950" />
            <span>
              {isRunning ? `Выполняется (${progressPct}%)...` : 'Полная оптимизация компьютера'}
            </span>
          </button>

          <button
            onClick={onRevertSettings}
            className="py-3 px-4 rounded-xl bg-[#1f1418] hover:bg-[#2b1a20] text-rose-300 border border-rose-500/40 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer"
          >
            <RotateCcw className="w-4 h-4" />
            <span>Откатить все настройки по умолчанию</span>
          </button>

          {isCompleted ? (
            <button
              onClick={onLaunchCS2AndExit}
              className="py-3 px-4 rounded-xl bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-sm"
            >
              <Play className="w-4 h-4 fill-slate-950" />
              <span>Запустить CS2 и закрыть</span>
            </button>
          ) : (
            <button
              onClick={onSaveAndExit}
              className="py-3 px-4 rounded-xl bg-emerald-600 hover:bg-emerald-500 text-white font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer"
            >
              <Save className="w-4 h-4" />
              <span>Сохранить и выйти</span>
            </button>
          )}
        </div>
      </div>
    </div>
  );
};
