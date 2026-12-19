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
import { GitHubToolsCard } from '../GitHubToolsCard';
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
  onLog,
}) => {
  const [isTestingMouse, setIsTestingMouse] = useState(false);
  const [liveMouseSamples, setLiveMouseSamples] = useState(0);
  const [copiedCleanPs, setCopiedCleanPs] = useState(false);
  const [copiedPreMatchPs, setCopiedPreMatchPs] = useState(false);
  const [isRefreshingTemps, setIsRefreshingTemps] = useState(false);
  const [copiedLhmCmd, setCopiedLhmCmd] = useState(false);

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
    try {
      navigator.clipboard.writeText('winget install --id LibreHardwareMonitor.LibreHardwareMonitor --exact');
      setCopiedLhmCmd(true);
      onLog('[Датчики] Скопирована команда установки LibreHardwareMonitor через WinGet.');
      setTimeout(() => setCopiedLhmCmd(false), 2000);
    } catch {
      // ignore
    }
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
              Обнаружена частота {specs.ramSpeedMhz} MHz вместо {specs.ramRatedSpeedMhz || 'паспортной'}. Включите XMP / EXPO в BIOS для ощутимого прироста 1% Low FPS в CS2.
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

      {/* 1. WMI / BIOS Diagnostics + AI Analysis */}
      <div className="glass-panel rounded-2xl p-5 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <Cpu className="w-4.5 h-4.5 text-[#2563EB]" />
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
              <span>Считать WMI / BIOS</span>
            </button>
            <button
              onClick={onOpenAIModal}
              data-htip="pc_btn_ai"
              className="px-3.5 py-2 rounded-xl bg-[#2563EB] hover:bg-blue-500 text-white text-xs font-bold flex items-center gap-1.5 cursor-pointer shadow-sm"
            >
              <Sparkles className="w-3.5 h-3.5" />
              <span>ИИ-Анализ</span>
            </button>
          </div>
        </div>

        {/* 4 Hardware Cards */}
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-3 text-xs">
          <div data-htip="pc_card_cpu" className="p-3 rounded-xl glass-subpanel space-y-1 cursor-help">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ПРОЦЕССОР (CPU)</span>
              <Cpu className="w-3.5 h-3.5 text-[#2563EB]" />
            </div>
            <div className="text-slate-100 font-bold truncate">
              {specs.cpu}
            </div>
            <div className="text-[11px] font-mono text-slate-400 tabular-nums">
              Потоков: {specs.cpuCores} · Темп:{' '}
              {specs.cpuTempCelsius ? `${specs.cpuTempCelsius}°C` : 'через WMI'}
            </div>
          </div>

          <div data-htip="pc_card_gpu" className="p-3 rounded-xl glass-subpanel space-y-1 cursor-help">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ВИДЕОКАРТА (GPU)</span>
              <Activity className="w-3.5 h-3.5 text-[#10B981]" />
            </div>
            <div className="text-slate-100 font-bold truncate">
              {specs.gpu}
            </div>
            <div className="text-[11px] font-mono text-slate-400 tabular-nums">
              VRAM: {specs.vram} · HAGS: {specs.hagsEnabled ? 'Вкл' : 'Авто'}
            </div>
          </div>

          <div data-htip="pc_card_ram" className="p-3 rounded-xl glass-subpanel space-y-1 cursor-help">
            <div className="flex items-center justify-between text-slate-400 font-mono text-[10.5px]">
              <span>ОПЕРАТИВНАЯ ПАМЯТЬ</span>
              <HardDrive className="w-3.5 h-3.5 text-[#2563EB]" />
            </div>
            <div className="text-slate-100 font-bold tabular-nums">
              {specs.ramTotalGb ? `${specs.ramTotalGb} GB (${specs.ramType})` : specs.ramType}
            </div>
            <div
              className={`text-[11px] font-mono tabular-nums ${
                specs.ramChannelMode?.includes('Single') ? 'text-amber-400' : 'text-[#10B981]'
              }`}
            >
              {specs.ramChannelMode || 'Dual/Single через WMI'}{' '}
              {specs.ramSpeedMhz ? `· ${specs.ramSpeedMhz} MHz` : ''}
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
              BIOS: {specs.bios.version} · XMP: {specs.bios.xmpExpoStatus === 'Active' ? 'Вкл' : 'JEDEC'}
            </div>
          </div>
        </div>

        {/* Honest Hardware Temperatures & Sensors (WMI / LibreHardwareMonitor) */}
        <div className="p-4 rounded-xl glass-subpanel space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2 text-xs font-bold text-slate-200">
              <Activity className="w-4 h-4 text-[#10B981]" />
              <span>Датчики температур (WMI / ACPI / LibreHardwareMonitor)</span>
            </div>
            <div className="flex items-center gap-2">
              <button
                onClick={copyLhmWinGet}
                className="px-2.5 py-1 rounded-lg bg-emerald-500/15 hover:bg-emerald-500/25 text-emerald-300 border border-emerald-500/35 text-[11px] font-semibold transition-colors cursor-pointer flex items-center gap-1"
                title="Скопировать команду WinGet для установки LibreHardwareMonitor"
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
              <div className="text-[10px] text-slate-400">
                {hasWmiTemp ? (specs.cpuTempCelsius! >= 85 ? 'Высокая!' : 'Реальный WMI') : 'Нужен отчёт WMI'}
              </div>
            </div>
            <div data-htip="pc_sensor_tile" className="p-2.5 rounded-xl bg-[#131B2E]/65 border border-white/10 text-center space-y-0.5 cursor-help">
              <div className="text-[10px] text-slate-400 font-mono">GPU Core</div>
              <div className="text-xs font-bold text-blue-300 pt-0.5">Через LHM / Драйвер</div>
              <div className="text-[10px] text-slate-400">Браузер не читает GPU°C</div>
            </div>
            <div data-htip="pc_sensor_tile" className="p-2.5 rounded-xl bg-[#131B2E]/65 border border-white/10 text-center space-y-0.5 cursor-help">
              <div className="text-[10px] text-slate-400 font-mono">SSD / NVMe</div>
              <div className="text-xs font-bold text-blue-300 pt-0.5">Через LHM / SMART</div>
              <div className="text-[10px] text-slate-400">Свободно: {specs.systemDriveFreeGb ? `${specs.systemDriveFreeGb} GB` : '—'}</div>
            </div>
            <div data-htip="pc_sensor_tile" className="p-2.5 rounded-xl bg-[#131B2E]/65 border border-white/10 text-center space-y-0.5 cursor-help">
              <div className="text-[10px] text-slate-400 font-mono">Защита CPU</div>
              <div className="text-xs font-bold text-[#10B981] pt-0.5">Авто-лимит</div>
              <div className="text-[10px] text-slate-400">99% только для ноутбука</div>
            </div>
          </div>
        </div>

        {/* Screen Frame-Pacing & Mouse Polling Rate micro-tests */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3 text-xs">
          <div className="p-3 rounded-xl glass-subpanel flex items-center justify-between gap-2">
            <div className="min-w-0">
              <div className="flex items-center gap-1.5 font-semibold text-slate-200">
                <Gauge className="w-3.5 h-3.5 text-[#2563EB]" />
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
              data-htip="pc_btn_test_mouse"
              className="px-3 py-1.5 rounded-lg bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/40 font-mono text-[11px] cursor-pointer shrink-0 disabled:opacity-50"
            >
              {isTestingMouse ? 'Водите...' : 'Тест мыши'}
            </button>
          </div>
        </div>
      </div>

      {/* 2. Pre-Match Cleaner Card + Quick Clean + Mouse 1:1 */}
      <div className="glass-panel rounded-2xl p-4 flex flex-col md:flex-row md:items-center justify-between gap-3">
        <div className="space-y-1">
          <h3 className="text-sm font-bold text-[#60A5FA] flex items-center gap-2">
            <CleanIcon className="w-4 h-4 text-[#2563EB]" />
            <span>🧹 Чистый старт перед матчем (Pre-Match Cleaner)</span>
          </h3>
          <p className="text-xs text-slate-300 leading-relaxed">
            Очищает <code className="text-[#60A5FA] font-mono">%TEMP%</code>, Standby List ОЗУ и сбрасывает DNS-кэш{' '}
            <span className="text-[#10B981] font-semibold">без удаления кэша шейдеров GPU</span> (исключены долгий старт и вылеты CS2).
          </p>
          {preMatchResult && (
            <p className="text-[11px] font-mono text-[#10B981]">
              {preMatchResult.freedMb > 0
                ? `✓ Очищено ~${preMatchResult.freedMb.toFixed(1)} МБ %TEMP%, Standby RAM и DNS · ${preMatchResult.heavyAppsNote}`
                : `✓ ${preMatchResult.heavyAppsNote}`}
            </p>
          )}
        </div>

        <div className="flex items-center gap-2 shrink-0">
          <button
            onClick={copyPreMatchPs}
            data-htip="pc_btn_prematch_ps1"
            className="p-2 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 cursor-pointer flex items-center gap-1 text-[11px] font-mono"
          >
            {copiedPreMatchPs ? <Check className="w-3.5 h-3.5 text-[#10B981]" /> : <Copy className="w-3.5 h-3.5" />}
            <span>PS1</span>
          </button>
          <button
            onClick={onRunPreMatchClean}
            data-htip="pc_btn_prematch_clean"
            className="px-4 py-2 rounded-xl bg-[#2563EB] hover:bg-blue-500 text-white text-xs font-extrabold cursor-pointer whitespace-nowrap"
          >
            Чистый старт перед матчем
          </button>
        </div>
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        <div className="glass-panel rounded-2xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <Trash2 className="w-4 h-4 text-[#2563EB]" />
              <span>Быстрая очистка временных файлов (%temp%)</span>
            </h3>
            <p className="text-xs text-slate-400 font-mono tabular-nums">
              {tempCleanedMb !== null
                ? tempCleanedMb > 0
                  ? `✓ Очищено ${tempCleanedMb.toFixed(1)} МБ мусора (%TEMP% + C:\\Windows\\Temp)`
                  : '✓ Команда очистки %TEMP% скопирована для PowerShell (Win+X → Терминал)'
                : 'Удаляет старый кэш %temp% и Windows\\Temp с показом освобождённых МБ'}
            </p>
          </div>
          <div className="flex items-center gap-2 shrink-0">
            <button
              onClick={copyQuickCleanPs}
              data-htip="pc_btn_quickclean_ps1"
              className="p-2 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 cursor-pointer"
            >
              {copiedCleanPs ? <Check className="w-3.5 h-3.5 text-[#10B981]" /> : <Copy className="w-3.5 h-3.5" />}
            </button>
            <button
              onClick={onQuickCleanTemp}
              data-htip="pc_btn_quickclean"
              className="px-3.5 py-2 rounded-xl bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/40 text-xs font-bold cursor-pointer whitespace-nowrap transition-colors"
            >
              Быстрая очистка
            </button>
          </div>
        </div>

        <div className="glass-panel rounded-2xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="space-y-1">
            <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <Mouse className="w-4 h-4 text-[#10B981]" />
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
            data-htip="pc_btn_mouse_accel"
            className={`px-3.5 py-2 rounded-xl text-xs font-bold cursor-pointer shrink-0 transition-all ${
              mouseAccelDisabled
                ? 'bg-[#10B981]/20 text-[#10B981] border border-[#10B981]/40'
                : 'bg-[#2563EB] hover:bg-blue-500 text-white'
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

      {/* 3b. Curated VAC-Safe Open-Source GitHub Tools */}
      <GitHubToolsCard onLog={onLog} />

      {/* 4. Full PC Optimization (Split Independent Restore Point & Optimization Steps) */}
      <div className="glass-panel rounded-2xl p-5 border border-[#2563EB]/35 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
          <div>
            <h3 className="text-sm font-bold text-white flex items-center gap-2">
              <Zap className="w-4 h-4 text-[#10B981]" />
              <span>Полная оптимизация компьютера (Раздельные шаги + Точка восстановления)</span>
            </h3>
            <p className="text-xs text-slate-400 mt-0.5">
              Создавайте точку восстановления (<code className="text-slate-300 font-mono">Checkpoint-Computer</code> с временным снятием 24ч-лимита) и запускайте оптимизацию отдельно в фоне без зависаний.
            </p>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            <button
              onClick={onOpenExecutionLogs}
              data-htip="pc_btn_logs"
              className="px-2.5 py-1.5 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 text-xs font-mono flex items-center gap-1.5 cursor-pointer"
            >
              <Terminal className="w-3.5 h-3.5 text-[#3B82F6]" />
              <span>Журнал ({optimizationState.logs.length})</span>
            </button>
            <button
              onClick={onOpenScriptExport}
              data-htip="pc_btn_scripts"
              className="px-2.5 py-1.5 rounded-lg bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 text-xs font-mono flex items-center gap-1.5 cursor-pointer"
            >
              <Download className="w-3.5 h-3.5 text-[#10B981]" />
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
                  ? 'Все шаги безопасной оптимизации готовы!'
                  : 'Ожидание запуска оптимизации'}
            </span>
            <span className="text-[#10B981] font-bold">{progressPct}%</span>
          </div>
          <div className="h-2.5 w-full bg-[#0B0F19] rounded-full overflow-hidden border border-white/10">
            <div
              style={{ width: `${progressPct}%` }}
              className="h-full bg-gradient-to-r from-[#2563EB] to-[#10B981] transition-all duration-300"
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
                data-htip="pc_step_row"
                className={`px-3 py-2 rounded-xl border flex items-center justify-between gap-2 text-xs cursor-help ${
                  isCurrent
                    ? 'bg-[#2563EB]/20 border-[#2563EB]/60 text-white'
                    : isDone
                      ? 'bg-[#10B981]/10 border-[#10B981]/30 text-slate-200'
                      : 'glass-subpanel text-slate-400'
                }`}
              >
                <div className="flex items-center gap-2.5 min-w-0">
                  <span
                    className={`w-5 h-5 rounded-md flex items-center justify-center font-mono text-[11px] font-bold shrink-0 ${
                      isDone
                        ? 'bg-[#10B981]/20 text-[#10B981]'
                        : isCurrent
                          ? 'bg-[#2563EB] text-white'
                          : 'bg-white/5 text-slate-500'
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

        {/* Independent Action Buttons */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-2.5 pt-1">
          <button
            onClick={onCreateRestorePoint}
            disabled={isCreatingRestorePoint || isRunning}
            data-htip="pc_btn_restore_point"
            className="py-3 px-4 rounded-xl bg-[#2563EB] hover:bg-blue-500 text-white font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer disabled:opacity-50"
          >
            <ShieldCheck className="w-4 h-4" />
            <span>
              {isCreatingRestorePoint
                ? 'Создание точки и бэкапа...'
                : restorePointCreated
                  ? '✓ Точка восстановления и бэкап готовы (повторить)'
                  : 'Создать точку восстановления и бэкап реестра'}
            </span>
          </button>

          <button
            onClick={onStartOptimization}
            disabled={isRunning}
            data-htip="pc_btn_run_opt"
            className="py-3 px-4 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer disabled:opacity-50 shadow-lg shadow-[#10B981]/20"
          >
            <Zap className="w-4 h-4 fill-slate-950" />
            <span>
              {isRunning ? `Выполняется (${progressPct}%)...` : 'Выполнить оптимизацию системы'}
            </span>
          </button>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
          <button
            onClick={onRevertSettings}
            data-htip="pc_btn_revert"
            className="py-2.5 px-4 rounded-xl bg-rose-950/35 hover:bg-rose-950/55 text-rose-300 border border-rose-500/35 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer"
          >
            <RotateCcw className="w-4 h-4" />
            <span>Откатить все настройки по умолчанию</span>
          </button>

          {isCompleted ? (
            <button
              onClick={onLaunchCS2AndExit}
              data-htip="pc_btn_launch_exit"
              className="py-2.5 px-4 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer"
            >
              <Play className="w-4 h-4 fill-slate-950" />
              <span>Запустить CS2 и закрыть</span>
            </button>
          ) : (
            <button
              onClick={onSaveAndExit}
              data-htip="pc_btn_save_exit"
              className="py-2.5 px-4 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/10 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer"
            >
              <Save className="w-4 h-4 text-[#10B981]" />
              <span>Сохранить и выйти</span>
            </button>
          )}
        </div>
      </div>
    </div>
  );
};
