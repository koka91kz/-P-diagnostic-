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
import { MetricsHistoryEntry } from '../../services/metricsHistory';
import { ChangeLedgerEntry } from '../../services/changeLedger';
import {
  buildQuickCleanTempPowerShell,
  buildPreMatchCleanerPowerShell,
  buildTimerResolutionCheckPowerShell,
  buildWeakPcDebloatPowerShell,
  buildMsiModeCheckPowerShell,
  buildUsbSelectiveSuspendDisablePowerShell,
} from '../../data/optimizationScript';
import { DriverCenterBlock } from '../DriverCenterBlock';
import { GitHubToolsCard } from '../GitHubToolsCard';
import { copyToClipboard } from '../../utils/clipboard';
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
  ShieldCheck,
} from 'lucide-react';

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
  onCreateRestorePoint?: () => void;
  restorePointCreated?: boolean;
  isCreatingRestorePoint?: boolean;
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
  metricsHistory?: MetricsHistoryEntry[];
  changeLedger?: ChangeLedgerEntry[];
  onClearChangeLedger?: () => void;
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
  onCreateRestorePoint,
  restorePointCreated = false,
  isCreatingRestorePoint = false,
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
  metricsHistory = [],
  changeLedger = [],
  onClearChangeLedger,
  onLog,
}) => {
  const [isTestingMouse, setIsTestingMouse] = useState(false);
  const [liveMouseSamples, setLiveMouseSamples] = useState(0);
  const [copiedCleanPs, setCopiedCleanPs] = useState(false);
  const [copiedPreMatchPs, setCopiedPreMatchPs] = useState(false);
  const [isRefreshingTemps, setIsRefreshingTemps] = useState(false);
  const [copiedLhmCmd, setCopiedLhmCmd] = useState(false);
  const [copiedPowerTool, setCopiedPowerTool] = useState<string | null>(null);

  const hasWmiTemp = typeof specs.cpuTempCelsius === 'number' && specs.cpuTempCelsius > 0;

  const refreshTemps = () => {
    if (specs.source !== 'windows_report') {
      onLog('[Датчики] В браузере температуры ПК недоступны напрямую — откройте «Считать WMI / BIOS» или установите LibreHardwareMonitor.');
      onOpenImportModal();
      return;
    }
    setIsRefreshingTemps(true);
    setTimeout(() => {
      setIsRefreshingTemps(false);
      onLog(
        hasWmiTemp
          ? `[Датчики] По данным WMI-отчёта: ACPI ThermalZone = ${specs.cpuTempCelsius}°C. Для точных датчиков GPU/SSD/VRM используйте LibreHardwareMonitor.`
          : '[Датчики] Текущий WMI-отчёт не вернул температуру ACPI. Для точных температур установите LibreHardwareMonitor.'
      );
    }, 300);
  };

  const copyLhmWinGet = () => {
    void copyToClipboard('winget install --id LibreHardwareMonitor.LibreHardwareMonitor --exact');
    setCopiedLhmCmd(true);
    onLog('[Датчики] Скопирована команда установки LibreHardwareMonitor через WinGet.');
    setTimeout(() => setCopiedLhmCmd(false), 2000);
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
    void copyToClipboard(buildQuickCleanTempPowerShell());
    setCopiedCleanPs(true);
    setTimeout(() => setCopiedCleanPs(false), 1800);
  };

  const copyPreMatchPs = () => {
    void copyToClipboard(buildPreMatchCleanerPowerShell());
    setCopiedPreMatchPs(true);
    onLog('[Чистый старт] Скопирована PowerShell-команда безопасной очистки %TEMP% (кэш шейдеров GPU сохранён для быстрого старта CS2).');
    setTimeout(() => setCopiedPreMatchPs(false), 1800);
  };

  return (
    <div className="space-y-4">
      {/* XMP/EXPO Diagnostic Notice (Shown only when Desktop needs XMP attention) */}
      {!specs.isLaptop && specs.xmpNeedsAttentionDesktop && (
        <div className="rounded-2xl p-4 bg-amber-950/25 border border-amber-500/40 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <div className="flex items-center gap-2 text-xs font-bold text-slate-100">
              <AlertTriangle className="w-4 h-4 text-amber-400 shrink-0" />
              <span>Внимание: ОЗУ работает на базовой частоте JEDEC (без XMP / EXPO)</span>
            </div>
            <p className="text-xs text-slate-300 leading-relaxed">
              Обнаружена частота {specs.ramSpeedMhz} MHz вместо {specs.ramRatedSpeedMhz || 'паспортной'}. Включите XMP / EXPO в BIOS для прироста 1% Low FPS в CS2.
            </p>
          </div>
          <button
            onClick={onOpenAIModal}
            data-htip="pc_xmp_banner_btn"
            className="px-3 py-1.5 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-amber-300 border border-amber-500/35 text-xs font-semibold shrink-0 cursor-pointer"
          >
            Гид по BIOS (XMP/ReBAR)
          </button>
        </div>
      )}

      {/* 1. Primary 1-Click PC Boost Hero Card */}
      <div className="glass-panel rounded-2xl p-5 border border-[#7C3AED]/45 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h2 className="text-base sm:text-lg font-extrabold text-white flex items-center gap-2">
              <Zap className="w-5 h-5 text-[#10B981]" />
              <span>⚡ Буст ПК (Питание, Мышь 1:1 и Чистка %TEMP%)</span>
            </h2>
            <p className="text-xs text-slate-300 mt-0.5">
              {specs.source === 'windows_report'
                ? `Профиль: ${specs.deviceModeLabel || 'WMI / SMBIOS'} · Безопасная настройка без удаления кэша шейдеров GPU`
                : 'Безопасная настройка питания, ядер, отклика мыши и очистка временного мусора без риска для Windows'}
            </p>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            {specs.source === 'windows_report' && (
              <button
                onClick={onResetWindowsReport}
                data-htip="pc_btn_reset_wmi"
                className="p-2 rounded-xl bg-[#0B0F19]/75 hover:bg-white/10 text-slate-400 hover:text-slate-200 border border-white/10 cursor-pointer"
              >
                <RotateCcw className="w-3.5 h-3.5" />
              </button>
            )}
            <button
              onClick={onOpenImportModal}
              data-htip="pc_btn_read_wmi"
              className="px-3 py-2 rounded-xl bg-[#0B0F19]/75 hover:bg-white/10 text-slate-200 border border-white/10 text-xs font-semibold flex items-center gap-1.5 cursor-pointer"
            >
              <Upload className="w-3.5 h-3.5 text-[#2563EB]" />
              <span>WMI / BIOS</span>
            </button>
          </div>
        </div>

        {/* Main Action Row */}
        <div className="grid grid-cols-1 sm:grid-cols-12 gap-2.5">
          <button
            onClick={onStartOptimization}
            disabled={isRunning}
            data-htip="pc_btn_run_opt"
            className="sm:col-span-6 py-3.5 px-4 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-extrabold text-xs sm:text-sm flex items-center justify-center gap-2 transition-all cursor-pointer disabled:opacity-50 shadow-lg shadow-[#10B981]/20"
          >
            <Zap className="w-4 h-4 fill-slate-950" />
            <span>
              {isRunning
                ? `Выполнение (${progressPct}%)...`
                : isCompleted
                  ? '✓ Буст ПК выполнен (повторить)'
                  : '⚡ Выполнить буст ПК в 1 клик'}
            </span>
          </button>

          <button
            onClick={onRunPreMatchClean}
            data-htip="pc_btn_prematch_clean"
            className="sm:col-span-3 py-3 px-3 rounded-xl bg-[#2563EB]/25 hover:bg-[#2563EB] text-blue-200 hover:text-white border border-[#2563EB]/45 font-bold text-xs flex items-center justify-center gap-1.5 cursor-pointer transition-colors"
          >
            <CleanIcon className="w-3.5 h-3.5" />
            <span>Чистый старт</span>
          </button>

          <button
            onClick={onToggleMouseAccel}
            data-htip="pc_btn_mouse_accel"
            className={`sm:col-span-3 py-3 px-3 rounded-xl font-bold text-xs flex items-center justify-center gap-1.5 cursor-pointer transition-all border ${
              mouseAccelDisabled
                ? 'bg-[#10B981]/20 text-[#10B981] border-[#10B981]/40'
                : 'bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border-white/15'
            }`}
          >
            <Mouse className="w-3.5 h-3.5" />
            <span>{mouseAccelDisabled ? '✓ Мышь 1:1' : 'Мышь 1:1'}</span>
          </button>
        </div>

        {(isRunning || isCompleted) && (
          <div className="space-y-1">
            <div className="flex items-center justify-between text-[11px] font-mono tabular-nums text-slate-300">
              <span>
                {isRunning
                  ? `Шаг ${optimizationState.currentStepIndex + 1} из ${optimizationState.steps.length}...`
                  : '✓ Система оптимизирована'}
              </span>
              <span className="text-[#10B981] font-bold">{progressPct}%</span>
            </div>
            <div className="h-2 w-full bg-[#0B0F19] rounded-full overflow-hidden border border-white/10">
              <div
                style={{ width: `${progressPct}%` }}
                className="h-full bg-gradient-to-r from-[#2563EB] to-[#10B981] transition-all duration-300"
              />
            </div>
          </div>
        )}

        {preMatchResult && (
          <p className="text-[11px] font-mono text-[#10B981]">
            ✓ {preMatchResult.heavyAppsNote}
          </p>
        )}

        {/* 4 Concise Hardware Summary Cards */}
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-3 text-xs">
          <div data-htip="pc_card_cpu" className="p-3 rounded-xl glass-subpanel space-y-1 cursor-help">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ПРОЦЕССОР</span>
              <Cpu className="w-3.5 h-3.5 text-[#2563EB]" />
            </div>
            <div className="text-slate-100 font-bold truncate">{specs.cpu}</div>
            <div className="text-[11px] font-mono text-slate-400 tabular-nums">
              Потоков: {specs.cpuCores} · {specs.cpuTempCelsius ? `${specs.cpuTempCelsius}°C` : 'WMI'}
            </div>
          </div>

          <div data-htip="pc_card_gpu" className="p-3 rounded-xl glass-subpanel space-y-1 cursor-help">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ВИДЕОКАРТА</span>
              <Activity className="w-3.5 h-3.5 text-[#10B981]" />
            </div>
            <div className="text-slate-100 font-bold truncate">{specs.gpu}</div>
            <div className="text-[11px] font-mono text-slate-400 tabular-nums">
              VRAM: {specs.vram}
            </div>
          </div>

          <div data-htip="pc_card_ram" className="p-3 rounded-xl glass-subpanel space-y-1 cursor-help">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ПАМЯТЬ (ОЗУ)</span>
              <HardDrive className="w-3.5 h-3.5 text-[#2563EB]" />
            </div>
            <div className="text-slate-100 font-bold tabular-nums">
              {specs.ramTotalGb ? `${specs.ramTotalGb} GB (${specs.ramType})` : specs.ramType}
            </div>
            <div className={`text-[11px] font-mono tabular-nums ${specs.ramChannelMode?.includes('Single') ? 'text-amber-400' : 'text-[#10B981]'}`}>
              {specs.ramChannelMode || 'WMI'} {specs.ramSpeedMhz ? `· ${specs.ramSpeedMhz} MHz` : ''}
            </div>
          </div>

          <div data-htip="pc_card_bios" className="p-3 rounded-xl glass-subpanel space-y-1 cursor-help">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ПЛАТА И BIOS</span>
              <Shield className="w-3.5 h-3.5 text-[#10B981]" />
            </div>
            <div className="text-slate-100 font-bold truncate">
              {specs.bios.motherboardModel
                ? `${specs.bios.motherboardVendor} ${specs.bios.motherboardModel}`
                : specs.bios.manufacturer}
            </div>
            <div className="text-[11px] font-mono text-slate-400 truncate">
              BIOS: {specs.bios.version} · {specs.bios.xmpExpoStatus === 'Active' ? 'XMP Вкл' : 'JEDEC'}
            </div>
          </div>
        </div>
      </div>

      {/* 2. Collapsed Sensors, Frame/Mouse Benchmarks & Quick Temp Clean */}
      <details className="glass-panel rounded-2xl p-4 sm:p-5">
        <summary className="text-xs sm:text-sm font-bold text-slate-200 cursor-pointer select-none flex items-center justify-between gap-2">
          <span className="flex items-center gap-2">
            <Activity className="w-4 h-4 text-[#10B981]" />
            <span>Датчики температур, тесты герцовки/мыши и очистка %TEMP%</span>
          </span>
          <span className="text-[11px] font-mono text-slate-400">Раскрыть ▾</span>
        </summary>

        <div className="space-y-4 pt-4">
          <div className="p-4 rounded-xl glass-subpanel space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-xs font-bold text-slate-200">Датчики температур (WMI / LibreHardwareMonitor)</span>
              <div className="flex items-center gap-2">
                <button
                  onClick={copyLhmWinGet}
                  className="px-2.5 py-1 rounded-lg bg-emerald-500/15 hover:bg-emerald-500/25 text-emerald-300 border border-emerald-500/35 text-[11px] font-semibold transition-colors cursor-pointer flex items-center gap-1"
                >
                  {copiedLhmCmd ? <Check className="w-3 h-3" /> : <Copy className="w-3 h-3" />}
                  <span>{copiedLhmCmd ? 'WinGet LHM скопирован' : 'LHM (WinGet)'}</span>
                </button>
                <button
                  onClick={refreshTemps}
                  disabled={isRefreshingTemps}
                  data-htip="pc_btn_refresh_temps"
                  className="px-2.5 py-1 rounded-lg bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/40 text-[11px] font-semibold transition-colors cursor-pointer flex items-center gap-1.5"
                >
                  <RotateCcw className={`w-3 h-3 ${isRefreshingTemps ? 'animate-spin' : ''}`} />
                  <span>{specs.source === 'windows_report' ? 'Проверить WMI' : 'Загрузить WMI'}</span>
                </button>
              </div>
            </div>

            <div className="grid grid-cols-2 sm:grid-cols-4 gap-2.5 text-xs">
              <div data-htip="pc_sensor_tile" className="p-2.5 rounded-xl bg-[#131B2E]/65 border border-white/10 text-center space-y-0.5 cursor-help">
                <div className="text-[10px] text-slate-400 font-mono">CPU / ACPI WMI</div>
                <div className={`text-sm font-bold tabular-nums ${hasWmiTemp ? (specs.cpuTempCelsius! >= 85 ? 'text-rose-400' : 'text-[#10B981]') : 'text-slate-400'}`}>
                  {hasWmiTemp ? `${specs.cpuTempCelsius}°C` : '—'}
                </div>
              </div>
              <div data-htip="pc_sensor_tile" className="p-2.5 rounded-xl bg-[#131B2E]/65 border border-white/10 text-center space-y-0.5 cursor-help">
                <div className="text-[10px] text-slate-400 font-mono">GPU Core</div>
                <div className="text-xs font-bold text-blue-300 pt-0.5">Через LHM</div>
              </div>
              <div data-htip="pc_sensor_tile" className="p-2.5 rounded-xl bg-[#131B2E]/65 border border-white/10 text-center space-y-0.5 cursor-help">
                <div className="text-[10px] text-slate-400 font-mono">SSD / NVMe</div>
                <div className="text-xs font-bold text-blue-300 pt-0.5">{specs.systemDriveFreeGb ? `${specs.systemDriveFreeGb} GB` : '—'}</div>
              </div>
              <div data-htip="pc_sensor_tile" className="p-2.5 rounded-xl bg-[#131B2E]/65 border border-white/10 text-center space-y-0.5 cursor-help">
                <div className="text-[10px] text-slate-400 font-mono">Защита CPU</div>
                <div className="text-xs font-bold text-[#10B981] pt-0.5">Авто-лимит</div>
              </div>
            </div>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-3 text-xs">
            <div className="p-3 rounded-xl glass-subpanel flex items-center justify-between gap-2">
              <div className="min-w-0">
                <div className="flex items-center gap-1.5 font-semibold text-slate-200">
                  <Gauge className="w-3.5 h-3.5 text-[#2563EB]" />
                  <span>Герцовка экрана (Hz)</span>
                </div>
                <div className="text-[11px] font-mono text-slate-400 mt-0.5 tabular-nums truncate">
                  {frameBenchmark
                    ? `${frameBenchmark.measuredHz} Hz · ${frameBenchmark.fps} FPS · 1% Low: ${frameBenchmark.low1PercentFps}`
                    : 'Замер стабильности кадров (1.5 сек)'}
                </div>
              </div>
              <button
                onClick={onRunFrameBenchmark}
                disabled={isBenchmarkingFrames}
                data-htip="pc_btn_test_hz"
                className="px-3 py-1.5 rounded-lg bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/40 font-mono text-[11px] cursor-pointer shrink-0 disabled:opacity-50"
              >
                {isBenchmarkingFrames ? 'Замер...' : 'Тест Hz'}
              </button>
            </div>

            <div
              onPointerMove={handlePointerMove}
              className={`p-3 rounded-xl border flex items-center justify-between gap-2 transition-colors ${
                isTestingMouse
                  ? 'bg-[#2563EB]/20 border-[#2563EB] cursor-crosshair select-none'
                  : 'glass-subpanel'
              }`}
            >
              <div className="min-w-0">
                <div className="flex items-center gap-1.5 font-semibold text-slate-200">
                  <Mouse className="w-3.5 h-3.5 text-[#10B981]" />
                  <span>Опрос мыши (Polling Rate Hz)</span>
                </div>
                <div className="text-[11px] font-mono text-slate-400 mt-0.5 tabular-nums truncate">
                  {isTestingMouse
                    ? `Двигайте мышью... (${liveMouseSamples} тиков)`
                    : mousePolling
                      ? `${mousePolling.measuredHz} Hz · ${mousePolling.stabilityPercent}%`
                      : 'Замер 125–8000 Hz'}
                </div>
              </div>
              <button
                onClick={startMouseTest}
                disabled={isTestingMouse}
                data-htip="pc_btn_test_mouse"
                className="px-3 py-1.5 rounded-lg bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/40 font-mono text-[11px] cursor-pointer shrink-0 disabled:opacity-50"
              >
                {isTestingMouse ? 'Водите...' : 'Тест мыши'}
              </button>
            </div>
          </div>

          <div className="glass-subpanel rounded-xl p-3.5 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <div className="space-y-0.5">
              <div className="text-xs font-bold text-slate-100">Очистка %TEMP% + PS1 скрипт</div>
              <div className="text-[11px] text-slate-400 font-mono">
                {tempCleanedMb !== null ? '✓ Временные файлы очищены (шейдеры сохранены)' : 'Удаляет мусор из %temp% и Windows\\Temp'}
              </div>
            </div>
            <div className="flex items-center gap-2 shrink-0">
              <button
                onClick={copyPreMatchPs}
                data-htip="pc_btn_prematch_ps1"
                className="px-2.5 py-1.5 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 cursor-pointer flex items-center gap-1 text-[11px] font-mono"
              >
                {copiedPreMatchPs ? <Check className="w-3.5 h-3.5 text-[#10B981]" /> : <Copy className="w-3.5 h-3.5" />}
                <span>Чистый старт PS1</span>
              </button>
              <button
                onClick={copyQuickCleanPs}
                data-htip="pc_btn_quickclean_ps1"
                className="px-2.5 py-1.5 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 cursor-pointer flex items-center gap-1 text-[11px] font-mono"
              >
                {copiedCleanPs ? <Check className="w-3.5 h-3.5 text-[#10B981]" /> : <Copy className="w-3.5 h-3.5" />}
                <span>%TEMP% PS1</span>
              </button>
              <button
                onClick={onQuickCleanTemp}
                data-htip="pc_btn_quickclean"
                className="px-3 py-1.5 rounded-lg bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/40 text-xs font-bold cursor-pointer"
              >
                Очистить %TEMP%
              </button>
            </div>
          </div>
        </div>
      </details>

      {/* 3. Collapsed Drivers, GitHub Utilities, Restore Point, Steps & Revert */}
      <details className="glass-panel rounded-2xl p-4 sm:p-5">
        <summary className="text-xs sm:text-sm font-bold text-slate-200 cursor-pointer select-none flex items-center justify-between gap-2">
          <span className="flex items-center gap-2">
            <ShieldCheck className="w-4 h-4 text-[#3B82F6]" />
            <span>Драйверы, утилиты GitHub/WinGet, Точка восстановления и Откат настроек</span>
          </span>
          <span className="text-[11px] font-mono text-slate-400">Раскрыть ▾</span>
        </summary>

        <div className="space-y-4 pt-4">
          <DriverCenterBlock
            specs={specs}
            driverState={driverState}
            hasWindowsReport={specs.source === 'windows_report'}
            onOpenImportModal={onOpenImportModal}
            onOpenScriptExport={onOpenScriptExport}
            onLog={onLog}
          />

          {/* Power-утилиты ПК (TimerResolution 0.5 ms, Weak-PC Optimizer, MSI Mode, FanControl) */}
          <div className="glass-subpanel rounded-2xl p-4 space-y-3 border border-violet-500/25">
            <div>
              <h4 className="text-xs font-bold text-slate-100">
                ⚡ Тонкие инструменты ПК (TimerResolution, Hellzerg Optimizer, MSI Mode, FanControl)
              </h4>
              <p className="text-[11px] text-slate-400 mt-0.5">
                Обратимые команды без bcdedit: точный таймер Windows 11, очистка блоата для i5 5-го пок. и MSI Mode для видеокарты.
              </p>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-2">
              <button
                type="button"
                onClick={() => {
                  void copyToClipboard(buildTimerResolutionCheckPowerShell());
                  setCopiedPowerTool('timer');
                  onLog('[Буст ПК] Скопирован скрипт TimerResolution (GlobalTimerResolutionRequests=1 для Win11 + релиз 0.5 ms).');
                  setTimeout(() => setCopiedPowerTool(null), 2000);
                }}
                className="py-2 px-3 rounded-xl bg-[#0B0F19]/80 hover:bg-violet-950/50 text-violet-200 border border-violet-500/35 text-[11px] font-bold flex items-center justify-center gap-1.5 cursor-pointer transition-colors"
              >
                {copiedPowerTool === 'timer' ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5 text-violet-400" />}
                <span>{copiedPowerTool === 'timer' ? 'Скопировано!' : 'TimerResolution 0.5ms'}</span>
              </button>

              <button
                type="button"
                onClick={() => {
                  void copyToClipboard(buildWeakPcDebloatPowerShell());
                  setCopiedPowerTool('debloat');
                  onLog('[Буст ПК] Скопирован скрипт очистки фона (Bing/Виджеты/Copilot/DiagTrack + PowerThrottlingOff) в стиле hellzerg/optimizer.');
                  setTimeout(() => setCopiedPowerTool(null), 2000);
                }}
                className="py-2 px-3 rounded-xl bg-[#0B0F19]/80 hover:bg-blue-950/50 text-blue-200 border border-blue-500/35 text-[11px] font-bold flex items-center justify-center gap-1.5 cursor-pointer transition-colors"
              >
                {copiedPowerTool === 'debloat' ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5 text-blue-400" />}
                <span>{copiedPowerTool === 'debloat' ? 'Скопировано!' : 'Анти-блоат (слабый ПК)'}</span>
              </button>

              <button
                type="button"
                onClick={() => {
                  void copyToClipboard(buildMsiModeCheckPowerShell());
                  setCopiedPowerTool('msi');
                  onLog('[Буст ПК] Скопирован скрипт включения MSI Mode (MSISupported=1) для GPU и сетевой карты (GoInterruptPolicy).');
                  setTimeout(() => setCopiedPowerTool(null), 2000);
                }}
                className="py-2 px-3 rounded-xl bg-[#0B0F19]/80 hover:bg-emerald-950/50 text-emerald-200 border border-emerald-500/35 text-[11px] font-bold flex items-center justify-center gap-1.5 cursor-pointer transition-colors"
              >
                {copiedPowerTool === 'msi' ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5 text-emerald-400" />}
                <span>{copiedPowerTool === 'msi' ? 'Скопировано!' : 'MSI Mode (GPU + NIC)'}</span>
              </button>

              <button
                type="button"
                onClick={() => {
                  void copyToClipboard('winget install --id Rem0o.FanControl --exact --accept-package-agreements --accept-source-agreements');
                  setCopiedPowerTool('fan');
                  onLog('[Буст ПК] Скопирована команда WinGet для установки Rem0o/FanControl.');
                  setTimeout(() => setCopiedPowerTool(null), 2000);
                }}
                className="py-2 px-3 rounded-xl bg-[#0B0F19]/80 hover:bg-cyan-950/50 text-cyan-200 border border-cyan-500/35 text-[11px] font-bold flex items-center justify-center gap-1.5 cursor-pointer transition-colors"
              >
                {copiedPowerTool === 'fan' ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5 text-cyan-400" />}
                <span>{copiedPowerTool === 'fan' ? 'Скопировано!' : 'FanControl (WinGet)'}</span>
              </button>
            </div>

            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2 pt-1 border-t border-white/10">
              <span className="text-[11px] text-slate-400">
                USB Selective Suspend Fix (убирает микроотвалы мыши 1000–8000 Hz и USB Wi-Fi; также входит в «Буст Всё в 1 клик»).
                {metricsHistory.length > 0 && (
                  <> Последний замер: <strong className="text-emerald-300">{metricsHistory[metricsHistory.length - 1].label} ({metricsHistory[metricsHistory.length - 1].readinessScore}%)</strong>.</>
                )}
              </span>
              <button
                type="button"
                onClick={() => {
                  void copyToClipboard(buildUsbSelectiveSuspendDisablePowerShell());
                  setCopiedPowerTool('usb');
                  onLog('[Буст ПК] Скопирован скрипт отключения USB Selective Suspend (powercfg + USBHUB DisableSelectiveSuspend).');
                  setTimeout(() => setCopiedPowerTool(null), 2000);
                }}
                className="py-1.5 px-3 rounded-xl bg-emerald-950/40 hover:bg-emerald-900/50 text-emerald-200 border border-emerald-500/35 text-[11px] font-bold flex items-center justify-center gap-1.5 cursor-pointer shrink-0 transition-colors"
              >
                {copiedPowerTool === 'usb' ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5 text-emerald-400" />}
                <span>{copiedPowerTool === 'usb' ? 'PS1 скопирован!' : 'USB Suspend Off (PS1)'}</span>
              </button>
            </div>
          </div>

          <GitHubToolsCard onLog={onLog} />

          {/* Detailed 5 Steps & Restore/Revert */}
          <div className="glass-subpanel rounded-2xl p-4 space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-xs font-bold text-white">Подробные шаги оптимизации, бэкап и откат</span>
              <div className="flex items-center gap-2">
                <button
                  onClick={onOpenAIModal}
                  data-htip="pc_btn_ai"
                  className="px-2.5 py-1 rounded-lg bg-[#2563EB]/20 hover:bg-[#2563EB] text-blue-200 hover:text-white border border-[#2563EB]/40 text-[11px] font-bold flex items-center gap-1 cursor-pointer"
                >
                  <Sparkles className="w-3 h-3" />
                  <span>ИИ-Анализ</span>
                </button>
                <button
                  onClick={onOpenExecutionLogs}
                  data-htip="pc_btn_logs"
                  className="px-2.5 py-1 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 text-[11px] font-mono flex items-center gap-1 cursor-pointer"
                >
                  <Terminal className="w-3 h-3 text-[#3B82F6]" />
                  <span>Журнал ({optimizationState.logs.length})</span>
                </button>
                <button
                  onClick={onOpenScriptExport}
                  data-htip="pc_btn_scripts"
                  className="px-2.5 py-1 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 text-[11px] font-mono flex items-center gap-1 cursor-pointer"
                >
                  <Download className="w-3 h-3 text-[#10B981]" />
                  <span>Скрипты</span>
                </button>
              </div>
            </div>

            <div className="space-y-1.5">
              {optimizationState.steps.map((step: OptimizationStep, index: number) => {
                const isCurrent = isRunning && optimizationState.currentStepIndex === index;
                const isDone = step.status === 'completed';
                return (
                  <div
                    key={step.id}
                    data-htip="pc_step_row"
                    className={`px-3 py-2 rounded-xl border flex items-center justify-between gap-2 text-xs cursor-help ${
                      isCurrent
                        ? 'bg-[#2563EB]/20 border-[#2563EB]/60 text-white'
                        : isDone
                          ? 'bg-[#10B981]/10 border-[#10B981]/30 text-slate-200'
                          : 'bg-[#0B0F19]/60 border-white/10 text-slate-400'
                    }`}
                  >
                    <div className="flex items-center gap-2 min-w-0">
                      <span className={`w-5 h-5 rounded-md flex items-center justify-center font-mono text-[11px] font-bold shrink-0 ${isDone ? 'bg-[#10B981]/20 text-[#10B981]' : 'bg-white/5 text-slate-400'}`}>
                        {isDone ? <Check className="w-3 h-3" /> : step.id}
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

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-2 pt-1">
              <button
                onClick={onCreateRestorePoint}
                disabled={isCreatingRestorePoint || isRunning}
                data-htip="pc_btn_restore_point"
                className="py-2.5 px-3 rounded-xl bg-[#2563EB] hover:bg-blue-500 text-white font-bold text-xs flex items-center justify-center gap-1.5 cursor-pointer disabled:opacity-50"
              >
                <ShieldCheck className="w-4 h-4" />
                <span>{isCreatingRestorePoint ? 'Создание...' : restorePointCreated ? '✓ Точка готова' : 'Точка восстановления'}</span>
              </button>

              <button
                onClick={onRevertSettings}
                data-htip="pc_btn_revert"
                className="py-2.5 px-3 rounded-xl bg-rose-950/35 hover:bg-rose-950/55 text-rose-300 border border-rose-500/35 font-bold text-xs flex items-center justify-center gap-1.5 cursor-pointer"
              >
                <RotateCcw className="w-4 h-4" />
                <span>Откатить всё</span>
              </button>

              {isCompleted ? (
                <button
                  onClick={onLaunchCS2AndExit}
                  data-htip="pc_btn_launch_exit"
                  className="py-2.5 px-3 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-1.5 cursor-pointer"
                >
                  <Play className="w-4 h-4 fill-slate-950" />
                  <span>Запустить CS2</span>
                </button>
              ) : (
                <button
                  onClick={onSaveAndExit}
                  data-htip="pc_btn_save_exit"
                  className="py-2.5 px-3 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/10 font-bold text-xs flex items-center justify-center gap-1.5 cursor-pointer"
                >
                  <Save className="w-4 h-4 text-[#10B981]" />
                  <span>Сохранить профиль</span>
                </button>
              )}
            </div>
          </div>

          {/* Honest "Было → Стало" Change Ledger */}
          <div className="p-4 rounded-xl glass-subpanel border border-[#10B981]/25 space-y-2.5">
            <div className="flex items-center justify-between gap-2 flex-wrap">
              <div className="flex items-center gap-2 text-xs font-bold text-slate-100">
                <ShieldCheck className="w-4 h-4 text-[#10B981]" />
                <span>Журнал изменений «Было → Стало» (локально, до 60 записей)</span>
              </div>
              {changeLedger.length > 0 && onClearChangeLedger && (
                <button
                  type="button"
                  onClick={onClearChangeLedger}
                  className="px-2.5 py-1 rounded-lg bg-rose-950/35 hover:bg-rose-950/60 text-rose-300 border border-rose-500/30 text-[11px] font-semibold flex items-center gap-1 cursor-pointer"
                >
                  <Trash2 className="w-3 h-3" />
                  <span>Очистить</span>
                </button>
              )}
            </div>

            {changeLedger.length === 0 ? (
              <p className="text-xs text-slate-400">
                Журнал пуст — здесь автоматически фиксируется каждое выполненное изменение («Было → Стало»).
              </p>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-[11px] font-mono">
                  <thead>
                    <tr className="text-slate-400 border-b border-white/10">
                      <th className="py-1.5 pr-3">Время</th>
                      <th className="py-1.5 pr-3">Раздел</th>
                      <th className="py-1.5 pr-3">Параметр</th>
                      <th className="py-1.5 pr-3">Было</th>
                      <th className="py-1.5">Стало</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-white/5 text-slate-200">
                    {[...changeLedger]
                      .slice(-10)
                      .reverse()
                      .map((item) => (
                        <tr key={item.id}>
                          <td className="py-1.5 pr-3 text-slate-400 whitespace-nowrap">{item.displayTime}</td>
                          <td className={`py-1.5 pr-3 font-bold uppercase ${item.reverted ? 'text-rose-300' : 'text-emerald-400'}`}>
                            {item.reverted ? 'Откат' : item.area === 'all_in_one' ? '1-клик' : item.area}
                          </td>
                          <td className="py-1.5 pr-3 text-slate-100">{item.setting}</td>
                          <td className="py-1.5 pr-3 text-slate-400">{item.beforeValue}</td>
                          <td className="py-1.5 text-emerald-300">{item.afterValue}</td>
                        </tr>
                      ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      </details>
    </div>
  );
};
