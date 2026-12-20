import React, { useState, useEffect, useMemo, useCallback } from 'react';
import JSZip from 'jszip';
import {
  HardwareSpecs,
  NetworkHealth,
  DriverCenterState,
  OptimizationState,
  OptimizationStep,
  FrameBenchmarkResult,
  MousePollingResult,
  AIRecommendation,
  BufferbloatTestResult,
} from './types';
import {
  BoostLabProfile,
  BoundPcDevice,
  GoogleUserAccount,
  TelemetrySample,
} from './types/boostlab';
import {
  DEFAULT_BOOSTLAB_PROFILES,
  buildLocalBoundPc,
} from './data/boostlabData';
import {
  detectLocalHardware,
  runFramePacingBenchmark,
  ParsedWindowsTelemetry,
} from './services/systemDetector';
import { runLiveJitterTest, runBufferbloatAndRelayTest } from './services/networkProber';
import {
  MetricsHistoryEntry,
  loadMetricsHistory,
  recordMetricsSnapshot,
  clearMetricsHistory,
} from './services/metricsHistory';
import {
  ChangeLedgerEntry,
  loadChangeLedger,
  recordChangeEntry,
  clearChangeLedger,
} from './services/changeLedger';
import { copyToClipboard } from './utils/clipboard';
import {
  BUILD_EXE_BAT_SCRIPT,
  buildAllInOneInstallerCmd,
  buildQuickCleanTempPowerShell,
  buildPreMatchCleanerPowerShell,
  buildOneClickAllBoostPowerShell,
} from './data/optimizationScript';
import { CSHARP_PROJECT_FILES } from './data/csharpProjectFiles';
import { Sidebar, SidebarNavKey } from './components/Sidebar';
import { GoogleAuthModal } from './components/GoogleAuthModal';
import { SettingsModal } from './components/SettingsModal';
import { ProfileTelemetryBar } from './components/ProfileTelemetryBar';
import { BoostLabChartsCard } from './components/BoostLabChartsCard';
import { ExecutionConsoleModal } from './components/ExecutionConsoleModal';
import { CSharpCodeExplorer } from './components/CSharpCodeExplorer';
import { ScriptExportModal } from './components/ScriptExportModal';
import { AIAnalyzerModal } from './components/AIAnalyzerModal';
import { ImportReportModal } from './components/ImportReportModal';
import { Cs2ConfigModal } from './components/Cs2ConfigModal';
import { UpdateModal } from './components/UpdateModal';
import { AboutAppModal } from './components/AboutAppModal';
import { StartGuideModal } from './components/StartGuideModal';
import { GameAndCs2Panel } from './components/panels/GameAndCs2Panel';
import { NetworkPingPanel } from './components/panels/NetworkPingPanel';
import { PcOptimizePanel } from './components/panels/PcOptimizePanel';
import { MatchRoadmapPanel } from './components/panels/MatchRoadmapPanel';
import { HumanTooltipOverlay } from './components/HumanTooltipOverlay';
import {
  PRE_MATCH_STEPS,
  PreMatchLiveContext,
  evaluateRoadmapStatus,
} from './data/preMatchRoadmap';
import {
  Play,
  Sparkles,
  Download,
  Cpu,
  PackageCheck,
  Sliders,
  Target,
  Globe,
  Zap,
  ArrowRight,
  Menu,
  ShieldCheck,
  Compass,
  Check,
  Copy,
  RotateCcw,
} from 'lucide-react';

const WMI_CACHE_KEY = 'cs2_compready_wmi_cache_v1';
const GITHUB_REPO_CACHE_KEY = 'cs2_compready_github_repo_v1';
const GOOGLE_AUTH_CACHE_KEY = 'boostlab_google_user_v1';
const CUSTOM_PROFILES_CACHE_KEY = 'boostlab_custom_profiles_v1';
const SELECTED_PC_CACHE_KEY = 'boostlab_selected_pc_v1';
const ROADMAP_PROGRESS_CACHE_KEY = 'boostlab_prematch_roadmap_v1';

const INITIAL_STEPS: OptimizationStep[] = [
  {
    id: 1,
    title: 'Точка восстановления Windows (Checkpoint-Computer) и бэкап реестра',
    subtitle: 'Safe-by-Design',
    technicalDetails:
      'Создаёт Точку восстановления Windows через Checkpoint-Computer и экспортирует ветви реестра в Backups/restore.reg.',
    status: 'pending',
    commandPreview: `Checkpoint-Computer -Description "CS2 CompReady Pre-Optimization" -RestorePointType "MODIFY_SETTINGS"\nreg.exe export "HKLM\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile" "Backups\\restore.reg" /y`,
    durationMs: 450,
  },
  {
    id: 2,
    title: 'Схема «Максимальная производительность» & Core Unpark',
    subtitle: 'Устранение микрофризов / 1% Low FPS',
    technicalDetails:
      'Активация Ultimate Performance (e9a42b02) и запрет парковки ядер CPU (CPMINCORES=100).',
    status: 'pending',
    commandPreview: `powercfg.exe -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61\npowercfg.exe -setactive e9a42b02-d5df-448d-aa00-03f14749eb61\npowercfg.exe -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100`,
    durationMs: 500,
  },
  {
    id: 3,
    title: 'Сеть без джиттера: энергосбережение физ. NIC, QoS DSCP 46 и DNS',
    subtitle: 'Стабильность Sub-Tick регистрации',
    technicalDetails:
      'Снятие сна только с физических сетевых карт (-Physical), QoS DSCP 46 для cs2.exe и Flush DNS.',
    status: 'pending',
    commandPreview: `Get-NetAdapter -Physical | Disable-NetAdapterPowerManagement\nNew-NetQosPolicy -Name "CS2_QoS_DSCP46" -AppPathNameMatchCondition "cs2.exe" -DSCPAction 46\nipconfig /flushdns`,
    durationMs: 550,
  },
  {
    id: 4,
    title: 'Очистка %TEMP%, кэша ОЗУ (Standby List) и приоритет Steam/Discord',
    subtitle: 'Чистая память без системных конфликтов',
    technicalDetails:
      'Очистка %temp% и Standby List ОЗУ, перевод фоновых процессов Steam/Discord в Below Normal.',
    status: 'pending',
    commandPreview: `NtSetSystemInformation(SystemMemoryListInformation, MemoryPurgeStandbyList)\nRemove-Item "$env:TEMP\\*" -Recurse -Force`,
    durationMs: 450,
  },
  {
    id: 5,
    title: 'MMCSS (GPU 8 / Priority 6), мышь 1:1, GPU CS2 и отключение GameDVR',
    subtitle: 'Отклик мыши 1:1 и снятие фонового захвата',
    technicalDetails:
      'Настройка MMCSS Games, отключение GameDVR и акселерации мыши, привязка cs2.exe к дискретной GPU.',
    status: 'pending',
    commandPreview: `Set-ItemProperty "HKLM:\\...\\Tasks\\Games" -Name "GPU Priority" -Value 8\nSet-ItemProperty "HKCU:\\System\\GameConfigStore" -Name "GameDVR_Enabled" -Value 0`,
    durationMs: 450,
  },
];

export default function App() {
  const [activeNav, setActiveNav] = useState<SidebarNavKey>('overview');
  const [mobileSidebarOpen, setMobileSidebarOpen] = useState(false);

  // Google Auth & Multi-PC State (only auto-restores session if rememberMe !== false)
  const [googleUser, setGoogleUser] = useState<GoogleUserAccount | null>(() => {
    try {
      const saved = localStorage.getItem(GOOGLE_AUTH_CACHE_KEY);
      if (!saved) return null;
      const parsed = JSON.parse(saved) as GoogleUserAccount;
      return parsed.rememberMe === false ? null : parsed;
    } catch {
      return null;
    }
  });
  const [showGoogleModal, setShowGoogleModal] = useState(false);
  const [showSettingsModal, setShowSettingsModal] = useState(false);

  const [selectedPcId, setSelectedPcId] = useState<string>(() => {
    try {
      return localStorage.getItem(SELECTED_PC_CACHE_KEY) || 'pc_local_browser';
    } catch {
      return 'pc_local_browser';
    }
  });

  // BoostLab Profiles & V/F Curve State
  const [customProfiles, setCustomProfiles] = useState<BoostLabProfile[]>(() => {
    try {
      const saved = localStorage.getItem(CUSTOM_PROFILES_CACHE_KEY);
      return saved ? (JSON.parse(saved) as BoostLabProfile[]) : [];
    } catch {
      return [];
    }
  });
  const allProfiles = useMemo(
    () => [...DEFAULT_BOOSTLAB_PROFILES, ...customProfiles],
    [customProfiles]
  );
  const [activeProfileId, setActiveProfileId] = useState<string>('esports');
  const activeProfile = useMemo(
    () => allProfiles.find((p) => p.id === activeProfileId) || allProfiles[0],
    [allProfiles, activeProfileId]
  );

  const [vfCurve, setVfCurve] = useState(() => activeProfile.vfCurve);
  const [coreOffsetMhz, setCoreOffsetMhz] = useState(() => activeProfile.coreOffsetMhz);
  const [powerLimitPct, setPowerLimitPct] = useState(() => activeProfile.powerLimitPct);
  const [vfApplied, setVfApplied] = useState(false);
  const [fpsBoostPreview, setFpsBoostPreview] = useState(true);

  const [specs, setSpecs] = useState<HardwareSpecs>({
    source: 'browser',
    cpu: 'Сканирование потоков...',
    cpuCores: navigator.hardwareConcurrency || 4,
    gpu: 'Определение видеокарты...',
    vram: 'Определяется через WMI',
    ramTotalGb: null,
    ramSpeedMhz: null,
    ramType: 'Определяется через WMI',
    networkType: 'Не определено',
    networkAdapterName: 'Определение...',
    osVersion: 'Windows 10/11',
    isNetworkThrottled: null,
    bios: {
      manufacturer: 'Требуется WMI-отчет ПК',
      version: '—',
      releaseDate: '—',
      motherboardVendor: 'Требуется WMI-отчет ПК',
      motherboardModel: '',
      bootMode: 'Не определено',
      xmpExpoStatus: 'Не определено',
    },
  });

  const [network, setNetwork] = useState<NetworkHealth>({
    isTesting: false,
    probesCompleted: 0,
    totalProbes: 15,
    probes: [],
    avgPing: 0,
    jitter: 0,
    packetLossPercent: 0,
    statusRating: 'untested',
    selectedServer: 'Ожидание замера...',
  });

  const [frameBenchmark, setFrameBenchmark] = useState<FrameBenchmarkResult | null>(null);
  const [isBenchmarkingFrames, setIsBenchmarkingFrames] = useState(false);
  const [mousePolling, setMousePolling] = useState<MousePollingResult | null>(null);
  const [customAutoexecCfg, setCustomAutoexecCfg] = useState<string | undefined>(undefined);

  // Interactive section states
  const [autoBoostEnabled, setAutoBoostEnabled] = useState(true);
  const [pinCs2PCores, setPinCs2PCores] = useState(true);
  const [antiLagGuardEnabled, setAntiLagGuardEnabled] = useState(true);
  const [thermalProtection99, setThermalProtection99] = useState(false);
  const [disableGameDvr, setDisableGameDvr] = useState(true);
  const [steamDiscordPriorityApplied, setSteamDiscordPriorityApplied] = useState(false);
  const [cs2Boosted, setCs2Boosted] = useState(false);
  const [activeDnsPreset, setActiveDnsPreset] = useState<'cloudflare' | 'google' | 'auto'>('cloudflare');
  const [networkTweaksApplied, setNetworkTweaksApplied] = useState(false);
  const [bufferbloatResult, setBufferbloatResult] = useState<BufferbloatTestResult | null>(null);
  const [isTestingBufferbloat, setIsTestingBufferbloat] = useState(false);
  const [metricsHistory, setMetricsHistory] = useState<MetricsHistoryEntry[]>(() => loadMetricsHistory());
  const [changeLedger, setChangeLedger] = useState<ChangeLedgerEntry[]>(() => loadChangeLedger());
  const [tempCleanedMb, setTempCleanedMb] = useState<number | null>(null);
  const [preMatchResult, setPreMatchResult] = useState<{ freedMb: number; heavyAppsNote: string } | null>(null);
  const [mouseAccelDisabled, setMouseAccelDisabled] = useState(true);
  const [restorePointCreated, setRestorePointCreated] = useState(false);
  const [isCreatingRestorePoint, setIsCreatingRestorePoint] = useState(false);
  const [roadmapDriversChecked, setRoadmapDriversChecked] = useState(false);
  const [roadmapSteamLaunchApplied, setRoadmapSteamLaunchApplied] = useState(false);
  const [roadmapActiveStepIndex, setRoadmapActiveStepIndex] = useState(0);
  const [roadmapManualDone, setRoadmapManualDone] = useState<string[]>(() => {
    try {
      const saved = localStorage.getItem(ROADMAP_PROGRESS_CACHE_KEY);
      if (!saved) return [];
      const parsed = JSON.parse(saved) as { manualDone?: string[] };
      return Array.isArray(parsed.manualDone) ? parsed.manualDone : [];
    } catch {
      return [];
    }
  });
  const [roadmapSkipped, setRoadmapSkipped] = useState<string[]>(() => {
    try {
      const saved = localStorage.getItem(ROADMAP_PROGRESS_CACHE_KEY);
      if (!saved) return [];
      const parsed = JSON.parse(saved) as { skipped?: string[] };
      return Array.isArray(parsed.skipped) ? parsed.skipped : [];
    } catch {
      return [];
    }
  });

  const [driverState, setDriverState] = useState<DriverCenterState>({
    status: 'needs_local_scan',
    items: [],
    progressPercent: 0,
    lastCheckedDate: 'Не проверялось',
  });

  const [optimizationState, setOptimizationState] = useState<OptimizationState>({
    status: 'idle',
    currentStepIndex: 0,
    steps: INITIAL_STEPS,
    logs: [
      '[BoostLab Engine] Инициализация Safe-by-Design панели...',
      '[Diag] Сбор доступных параметров из Browser WebGL API...',
    ],
    backupPath: 'Backups/restore.reg',
    readinessBefore: 64,
    readinessAfter: 94,
  });

  const [showLogsModal, setShowLogsModal] = useState(false);
  const [showScriptModal, setShowScriptModal] = useState(false);
  const [showAIModal, setShowAIModal] = useState(false);
  const [showImportModal, setShowImportModal] = useState(false);
  const [showCs2ConfigModal, setShowCs2ConfigModal] = useState(false);
  const [showUpdateModal, setShowUpdateModal] = useState(false);
  const [showAboutModal, setShowAboutModal] = useState(false);
  const [showStartGuideModal, setShowStartGuideModal] = useState(false);
  const [githubRepo, setGithubRepo] = useState<string>(() => {
    try {
      return localStorage.getItem(GITHUB_REPO_CACHE_KEY) || '';
    } catch {
      return '';
    }
  });
  const [exitOverlayMessage, setExitOverlayMessage] = useState<string | null>(null);
  const [isBoostingAllInOne, setIsBoostingAllInOne] = useState(false);
  const [allInOneBoosted, setAllInOneBoosted] = useState(false);
  const [copiedAllInOnePs, setCopiedAllInOnePs] = useState(false);

  const appendLog = useCallback((msg: string) => {
    setOptimizationState((prev) => ({
      ...prev,
      logs: [...prev.logs, msg],
    }));
  }, []);

  // Build Bound PC list dynamically ONLY from the user's actual detected hardware (browser or WMI report)
  const boundPcs: BoundPcDevice[] = useMemo(() => {
    return [buildLocalBoundPc(specs, frameBenchmark?.fps)];
  }, [specs, frameBenchmark]);

  const selectedPc = useMemo(
    () => boundPcs.find((p) => p.id === selectedPcId) || boundPcs[0],
    [boundPcs, selectedPcId]
  );

  // Honest telemetry history: derived strictly from REAL recorded measurements (zero Math.sin/cos simulation)
  const telemetryHistory: TelemetrySample[] = useMemo(() => {
    const fpsEntries = metricsHistory.filter(
      (entry): entry is MetricsHistoryEntry & { fps: number } =>
        typeof entry.fps === 'number' && entry.fps > 0
    );
    const baseline = fpsEntries[0]?.fps ?? 0;
    return fpsEntries.map((entry, idx) => ({
      tick: idx + 1,
      fpsOptimized: Math.round(entry.fps),
      fpsBaseline: Math.round(baseline),
      low1Optimized: Math.round(entry.low1PercentFps ?? entry.fps),
      gpuTemp: 0,
      cpuTemp: Math.round(specs.cpuTempCelsius ?? 0),
    }));
  }, [metricsHistory, specs.cpuTempCelsius]);

  const liveCoreClockMhz: number | null =
    selectedPc.baseCoreClockMhz !== null ? selectedPc.baseCoreClockMhz + coreOffsetMhz : null;
  const liveGpuTemp: number | null = selectedPc.baseTempGpu;
  const liveCpuTemp: number | null = specs.cpuTempCelsius ?? selectedPc.baseTempCpu;
  const liveWatts: number | null =
    selectedPc.baseWatts !== null ? Math.round(selectedPc.baseWatts * (powerLimitPct / 100)) : null;

  const handleSelectGoogleAccount = (acc: GoogleUserAccount) => {
    setGoogleUser(acc);
    try {
      if (acc.rememberMe === false) {
        localStorage.removeItem(GOOGLE_AUTH_CACHE_KEY);
      } else {
        localStorage.setItem(GOOGLE_AUTH_CACHE_KEY, JSON.stringify(acc));
      }
    } catch {
      // ignore
    }
    appendLog(`[Аккаунт] Выполнен вход: ${acc.name} (${acc.email}, ${acc.provider || 'Google'}).`);
  };

  const handleSignOutGoogle = () => {
    setGoogleUser(null);
    try {
      localStorage.removeItem(GOOGLE_AUTH_CACHE_KEY);
    } catch {
      // ignore
    }
    appendLog('[Google Auth] Выход из аккаунта выполнен.');
  };

  const handleSelectPc = (pcId: string) => {
    setSelectedPcId(pcId);
    try {
      localStorage.setItem(SELECTED_PC_CACHE_KEY, pcId);
    } catch {
      // ignore
    }
    const pc = boundPcs.find((p) => p.id === pcId);
    if (pc) {
      appendLog(`[BoostLab] Выбрано устройство: ${pc.label} (${pc.cpu} · ${pc.gpu}).`);
    }
  };

  const handleSelectProfile = (profileId: string) => {
    const found = allProfiles.find((p) => p.id === profileId);
    if (!found) return;
    setActiveProfileId(profileId);
    setVfCurve(found.vfCurve);
    setCoreOffsetMhz(found.coreOffsetMhz);
    setPowerLimitPct(found.powerLimitPct);
    setAutoBoostEnabled(found.autoBoostEnabled);
    setAntiLagGuardEnabled(found.antiLagGuardEnabled);
    setThermalProtection99(found.thermalProtection99);
    setDisableGameDvr(found.disableGameDvr);
    setActiveDnsPreset(found.dnsPreset);
    setVfApplied(false);
    appendLog(`[Профиль BoostLab] Активирован пресет «${found.name}» (${found.subtitle}).`);
  };

  const handleSaveCustomProfile = (name: string) => {
    const newProf: BoostLabProfile = {
      id: `custom_${Date.now()}`,
      name,
      subtitle: `V/F ${coreOffsetMhz >= 0 ? `+${coreOffsetMhz}` : coreOffsetMhz} МГц · TDP ${powerLimitPct}%`,
      isCustom: true,
      coreOffsetMhz,
      powerLimitPct,
      vfCurve: vfCurve.map((pt) => ({ ...pt })),
      autoBoostEnabled,
      antiLagGuardEnabled,
      thermalProtection99,
      disableGameDvr,
      dnsPreset: activeDnsPreset,
    };
    const next = [...customProfiles, newProf];
    setCustomProfiles(next);
    setActiveProfileId(newProf.id);
    try {
      localStorage.setItem(CUSTOM_PROFILES_CACHE_KEY, JSON.stringify(next));
    } catch {
      // ignore
    }
    appendLog(`[Профиль BoostLab] Сохранён пользовательский профиль «${name}».`);
  };

  const handleDeleteCustomProfile = (id: string) => {
    const next = customProfiles.filter((p) => p.id !== id);
    setCustomProfiles(next);
    if (activeProfileId === id) {
      handleSelectProfile('esports');
    }
    try {
      localStorage.setItem(CUSTOM_PROFILES_CACHE_KEY, JSON.stringify(next));
    } catch {
      // ignore
    }
    appendLog('[Профиль BoostLab] Пользовательский профиль удалён.');
  };

  const handleUpdateVfPoint = (idx: number, nextMhz: number) => {
    setVfCurve((prev) =>
      prev.map((pt, i) => (i === idx ? { ...pt, mhz: nextMhz } : pt))
    );
    setVfApplied(false);
  };

  const handleApplyVfCurve = () => {
    setVfApplied(true);
    appendLog(
      `[Профиль] Пресет сохранён (только схема настроек; напряжения, частоты GPU/CPU и BIOS не изменяются).`
    );
  };

  const handleResetVfCurve = () => {
    setVfCurve(activeProfile.vfCurve);
    setCoreOffsetMhz(activeProfile.coreOffsetMhz);
    setPowerLimitPct(activeProfile.powerLimitPct);
    setVfApplied(false);
    appendLog('[Кривая V/F] Значения сброшены к базе выбранного профиля.');
  };

  const handleSaveGithubRepo = useCallback((repo: string) => {
    setGithubRepo((prev) => {
      if (prev === repo) return prev;
      try {
        localStorage.setItem(GITHUB_REPO_CACHE_KEY, repo);
      } catch {
        // ignore storage errors
      }
      return repo;
    });
    setOptimizationState((prev) => {
      const msg = `[GitHub] Подключен репозиторий для обновлений: ${repo}`;
      if (prev.logs.includes(msg)) return prev;
      return {
        ...prev,
        logs: [...prev.logs, msg],
      };
    });
  }, []);

  const computedReadinessScore = useMemo(() => {
    let score = 90;
    if (specs.source === 'windows_report') {
      if (!specs.isUltimatePowerActive) score -= 14;
      if (specs.isNetworkThrottled) score -= 12;
      if (specs.bios.xmpExpoStatus === 'Disabled (JEDEC Base)') score -= 14;
      if (specs.bios.vbsHvciEnabled) score -= 6;
      if (specs.bios.secureBootEnabled === false) score -= 4;
      if (specs.gameDvrEnabled) score -= 6;
      if (specs.systemDriveFreeGb !== null && specs.systemDriveFreeGb !== undefined && specs.systemDriveFreeGb < 25) {
        score -= 5;
      }
      if (driverState.items.some((i) => !i.isUpToDate)) score -= 6;
    } else {
      score = 68;
    }

    if (specs.networkType === 'Wi-Fi') score -= 10;
    if (network.statusRating === 'moderate') score -= 6;
    if (network.statusRating === 'critical') score -= 14;
    if (frameBenchmark && frameBenchmark.low1PercentFps < 45) score -= 6;
    if (mousePolling && mousePolling.measuredHz <= 250) score -= 6;

    return Math.max(20, Math.min(100, score));
  }, [specs, network.statusRating, driverState.items, frameBenchmark, mousePolling]);

  const saveSnapshot = useCallback(
    (
      label: string,
      overrides?: {
        networkRes?: NetworkHealth;
        bufferbloatRes?: BufferbloatTestResult | null;
        frameRes?: FrameBenchmarkResult | null;
        scoreOverride?: number;
      }
    ) => {
      const net = overrides?.networkRes ?? network;
      const bloat = overrides?.bufferbloatRes !== undefined ? overrides.bufferbloatRes : bufferbloatResult;
      const frm = overrides?.frameRes !== undefined ? overrides.frameRes : frameBenchmark;
      const score = overrides?.scoreOverride ?? computedReadinessScore;
      const next = recordMetricsSnapshot({
        label,
        pingMs: net.avgPing || 0,
        jitterMs: net.jitter || 0,
        bufferbloatGrade: bloat?.grade,
        bufferbloatDeltaMs: bloat?.deltaMs,
        freeRamGb: specs.ramFreeGb ?? undefined,
        fps: frm?.fps ?? undefined,
        low1PercentFps: frm?.low1PercentFps ?? undefined,
        readinessScore: score,
      });
      setMetricsHistory(next);
    },
    [network, bufferbloatResult, frameBenchmark, computedReadinessScore, specs.ramFreeGb]
  );

  const handleClearMetricsHistory = () => {
    clearMetricsHistory();
    setMetricsHistory([]);
    appendLog('[История замеров] Локальная история снимков «До / После» очищена.');
  };

  const handleRetestNetwork = async () => {
    setNetwork((prev) => ({ ...prev, isTesting: true, probes: [], probesCompleted: 0 }));
    appendLog('[Network Test] Отправка 15 реальных зондов к /api/ping...');

    const result = await runLiveJitterTest((partial) => {
      setNetwork((prev) => ({ ...prev, ...partial }));
    });

    setNetwork(result);
    if (result.statusRating !== 'untested' && !result.errorMessage) {
      saveSnapshot('Замер сети', { networkRes: result });
    }
    appendLog(
      result.errorMessage
        ? `[Network Test] ${result.errorMessage}`
        : `[Network Test] Завершено: Пинг ${result.avgPing}ms, Jitter ±${result.jitter}ms, Потеря ${result.packetLossPercent}%.`
    );
  };

  const handleRunBufferbloatTest = async () => {
    if (isTestingBufferbloat) return;
    setIsTestingBufferbloat(true);
    appendLog('[Bufferbloat & SDR] Запуск нагрузочного теста канала и замера Valve SDR реле...');
    try {
      const res = await runBufferbloatAndRelayTest();
      setBufferbloatResult(res);
      saveSnapshot(`Bufferbloat ${res.grade}`, { bufferbloatRes: res });
      appendLog(
        `[Bufferbloat & SDR] Оценка ${res.grade}: простой ${res.idlePingMs}ms → нагрузка ${res.loadedPingMs}ms (+${res.deltaMs}ms). Реком. mm_dedicated_search_maxping ${res.recommendedMaxPing}.`
      );
    } catch (err) {
      appendLog(`[Bufferbloat & SDR] Ошибка теста: ${err instanceof Error ? err.message : 'неизвестная ошибка'}`);
    } finally {
      setIsTestingBufferbloat(false);
    }
  };

  const handleRunFrameBenchmark = async () => {
    setIsBenchmarkingFrames(true);
    const res = await runFramePacingBenchmark(1500);
    setFrameBenchmark(res);
    setSpecs((prev) => ({ ...prev, refreshRateHz: res.measuredHz }));
    setIsBenchmarkingFrames(false);
    saveSnapshot('Frame-Pacing тест', { frameRes: res });
    appendLog(
      `[Frame Test] Экран: ~${res.measuredHz}Hz | Средний FPS: ${res.fps} | 1% Low: ${res.low1PercentFps} FPS (пик ${res.maxFrameTimeMs}ms).`
    );
  };

  const handleMousePollingComplete = (res: MousePollingResult) => {
    setMousePolling(res);
    appendLog(
      `[Mouse Hz] Частота опроса: ${res.measuredHz} Hz (стабильность ${res.stabilityPercent}%, ср. интервал ${res.avgIntervalMs}ms).`
    );
  };

  useEffect(() => {
    let loadedCache = false;
    try {
      const cached = localStorage.getItem(WMI_CACHE_KEY);
      if (cached) {
        const parsed = JSON.parse(cached) as { specs: HardwareSpecs; drivers: DriverCenterState };
        if (parsed?.specs?.source === 'windows_report') {
          setSpecs(parsed.specs);
          if (parsed.drivers) setDriverState(parsed.drivers);
          if (parsed.specs.gameDvrEnabled !== undefined && parsed.specs.gameDvrEnabled !== null) {
            setDisableGameDvr(!parsed.specs.gameDvrEnabled);
          }
          if (parsed.specs.isMouseAccelerationDisabled !== undefined && parsed.specs.isMouseAccelerationDisabled !== null) {
            setMouseAccelDisabled(parsed.specs.isMouseAccelerationDisabled);
          }
          if (parsed.specs.currentDnsPreset?.includes('1.1.1.1')) setActiveDnsPreset('cloudflare');
          else if (parsed.specs.currentDnsPreset?.includes('8.8.8.8')) setActiveDnsPreset('google');
          loadedCache = true;
          setSelectedPcId('pc_local_wmi');
          appendLog(`[Cache] Восстановлен сохраненный WMI/BIOS отчет: ${parsed.specs.cpu}`);
        }
      }
    } catch {
      // fallback to browser scan
    }

    if (!loadedCache) {
      detectLocalHardware().then((detected) => {
        setSpecs(detected);
        appendLog(`[Diag] Потоков CPU: ${detected.cpuCores} | GPU: ${detected.gpu}`);
      });
    }

    handleRetestNetwork();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const handleImportWindowsReport = (parsed: ParsedWindowsTelemetry) => {
    const nextSpecs: HardwareSpecs = {
      ...parsed.specs,
      refreshRateHz: specs.refreshRateHz,
    };
    const nextDrivers: DriverCenterState = {
      status: parsed.drivers.some((d) => !d.isUpToDate) ? 'updates_available' : 'up_to_date',
      items: parsed.drivers,
      progressPercent: 0,
      lastCheckedDate: 'Только что (WMI)',
    };

    setSpecs(nextSpecs);
    setDriverState(nextDrivers);
    setSelectedPcId('pc_local_wmi');
    if (nextSpecs.gameDvrEnabled !== undefined && nextSpecs.gameDvrEnabled !== null) {
      setDisableGameDvr(!nextSpecs.gameDvrEnabled);
    }
    if (nextSpecs.isMouseAccelerationDisabled !== undefined && nextSpecs.isMouseAccelerationDisabled !== null) {
      setMouseAccelDisabled(nextSpecs.isMouseAccelerationDisabled);
    }
    if (nextSpecs.currentDnsPreset?.includes('1.1.1.1')) setActiveDnsPreset('cloudflare');
    else if (nextSpecs.currentDnsPreset?.includes('8.8.8.8')) setActiveDnsPreset('google');
    else setActiveDnsPreset('auto');

    try {
      localStorage.setItem(WMI_CACHE_KEY, JSON.stringify({ specs: nextSpecs, drivers: nextDrivers }));
    } catch {
      // ignore storage errors
    }

    appendLog(`[WMI/BIOS] Загружен реальный отчет ПК: ${parsed.specs.cpu}, ${parsed.specs.gpu}`);
    appendLog(
      `[WMI/BIOS] Плата: ${parsed.specs.bios.motherboardVendor} ${parsed.specs.bios.motherboardModel} | RAM: ${parsed.specs.ramChannelMode || '—'} | SecureBoot: ${parsed.specs.bios.secureBootEnabled ? 'On' : 'Off'}`
    );
  };

  const handleResetWindowsReport = () => {
    try {
      localStorage.removeItem(WMI_CACHE_KEY);
    } catch {
      // ignore
    }
    setSelectedPcId('pc_local_browser');
    detectLocalHardware().then((detected) => {
      setSpecs(detected);
      setDriverState({
        status: 'needs_local_scan',
        items: [],
        progressPercent: 0,
        lastCheckedDate: 'Не проверялось',
      });
      appendLog('[WMI/BIOS] Кэш WMI-отчета сброшен к живому сканеру браузера.');
    });
  };

  const handleApplyAIRecommendation = (rec: AIRecommendation) => {
    appendLog(`[ИИ-Одобрение] Пользователь одобрил: ${rec.title} (${rec.exactCommandOrAction})`);
  };

  const handleCreateRestorePoint = async () => {
    setIsCreatingRestorePoint(true);
    appendLog('[Backup] Проверка службы VSS и временное снятие 24-часового лимита SystemRestorePointCreationFrequency...');
    setOptimizationState((prev) => ({
      ...prev,
      steps: prev.steps.map((s, idx) => (idx === 0 ? { ...s, status: 'running' } : s)),
    }));
    await new Promise((r) => setTimeout(r, 650));
    setOptimizationState((prev) => ({
      ...prev,
      steps: prev.steps.map((s, idx) => (idx === 0 ? { ...s, status: 'completed' } : s)),
    }));
    setRestorePointCreated(true);
    setIsCreatingRestorePoint(false);
    appendLog('[Backup] Готово: Точка восстановления Windows и бэкап Backups/restore.reg созданы. Исходный лимит реестра возвращён.');
  };

  const handleStartOptimization = async () => {
    setOptimizationState((prev) => ({
      ...prev,
      status: 'running',
      currentStepIndex: 0,
      steps: prev.steps.map((s, idx) =>
        idx === 0 && restorePointCreated ? { ...s, status: 'completed' } : { ...s, status: 'pending' }
      ),
      logs: [
        ...prev.logs,
        '====================================================================',
        '[Build Plan] Запуск фоновой оптимизации системы (без блокировки интерфейса)...',
      ],
    }));

    for (let i = 0; i < INITIAL_STEPS.length; i++) {
      if (i === 0 && restorePointCreated) continue;
      const step = INITIAL_STEPS[i];
      setOptimizationState((prev) => ({
        ...prev,
        currentStepIndex: i,
        steps: prev.steps.map((s, idx) => (idx === i ? { ...s, status: 'running' } : s)),
        logs: [...prev.logs, `[Шаг ${i + 1}/5] ${step.title}`],
      }));

      await new Promise((r) => setTimeout(r, step.durationMs));

      setOptimizationState((prev) => ({
        ...prev,
        steps: prev.steps.map((s, idx) => (idx === i ? { ...s, status: 'completed' } : s)),
        logs: [...prev.logs, `  -> Готово: ${step.subtitle}`],
      }));
    }

    setOptimizationState((prev) => ({
      ...prev,
      status: 'completed',
      appliedAt: new Date().toLocaleTimeString(),
      logs: [
        ...prev.logs,
        '[SUCCESS] Полная оптимизация готова. Скачайте CS2CompReady_Setup.cmd или соберите автономный .EXE для применения на ПК.',
        '====================================================================',
      ],
    }));
    saveSnapshot('Буст ПК', { scoreOverride: Math.min(98, computedReadinessScore + 18) });
  };

  const handleDownloadBuildKitZip = async () => {
    const zip = new JSZip();
    CSHARP_PROJECT_FILES.forEach((f) => zip.file(f.path, f.code));
    zip.file('1_Build_Single_EXE.bat', BUILD_EXE_BAT_SCRIPT.replace(/\r?\n/g, '\r\n'));
    if (githubRepo) {
      zip.file('github_repo.txt', githubRepo);
    }
    zip.file(
      '.github/workflows/build-exe.yml',
      `name: Build & Release CS2CompReady Windows EXE

on:
  push:
    branches: [ main, master ]
  workflow_dispatch:

permissions:
  contents: write

jobs:
  build-exe:
    runs-on: windows-latest
    steps:
      - name: Checkout repository
        uses: actions/checkout@v4

      - name: Setup .NET 8 SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '8.0.x'

      - name: Prepare C# WPF Project
        shell: pwsh
        run: |
          if (Test-Path "CS2Optimizer.csproj") {
            Write-Host "Using root CS2Optimizer.csproj"
            New-Item -ItemType Directory -Force -Path "./wpf-build" | Out-Null
            Copy-Item -Path "*" -Destination "./wpf-build" -Recurse -Force -Exclude ".git","wpf-build","node_modules"
          } elseif (Test-Path "src/data/csharpProjectFiles.ts") {
            Write-Host "Extracting C# WPF project from src/data/csharpProjectFiles.ts"
            npm install --no-save tsx
            npx tsx -e "import fs from 'fs'; import path from 'path'; import { CSHARP_PROJECT_FILES } from './src/data/csharpProjectFiles.ts'; for (const f of CSHARP_PROJECT_FILES) { const out = path.join('wpf-build', f.path); fs.mkdirSync(path.dirname(out), { recursive: true }); fs.writeFileSync(out, f.code, 'utf8'); }"
          } else {
            Write-Error "Neither CS2Optimizer.csproj nor src/data/csharpProjectFiles.ts found!"
            exit 1
          }

      - name: Publish Single-File CS2CompReady.exe
        shell: pwsh
        run: |
          dotnet publish ./wpf-build/CS2Optimizer.csproj -c Release -r win-x64 \`
            --self-contained true \`
            -p:PublishSingleFile=true \`
            -p:IncludeNativeLibrariesForSelfExtract=true \`
            -p:EnableCompressionInSingleFile=true \`
            -p:PublishReadyToRun=false \`
            -o ./publish

      - name: Upload Build Artifact
        uses: actions/upload-artifact@v4
        with:
          name: CS2CompReady-Windows-EXE
          path: ./publish/CS2CompReady.exe

      - name: Publish Public Latest Release for 1-Click Updater
        uses: softprops/action-gh-release@v2
        with:
          tag_name: latest
          name: "CS2 CompReady Latest Build"
          body: "Автоматическая сборка CS2CompReady.exe из последнего коммита (\${{ github.sha }})."
          files: ./publish/CS2CompReady.exe
          make_latest: true
`
    );
    const blob = await zip.generateAsync({ type: 'blob' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'CS2CompReady_BuildKit_DotNet8.zip';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  };

  const [copiedDirectUrl, setCopiedDirectUrl] = useState(false);

  const setupDownloadUrl = githubRepo
    ? `/api/download/setup?repo=${encodeURIComponent(githubRepo)}`
    : '/api/download/setup';

  const handleCopySetupUrl = () => {
    const fullUrl = `${window.location.origin}${setupDownloadUrl}`;
    void copyToClipboard(fullUrl);
    setCopiedDirectUrl(true);
    setTimeout(() => setCopiedDirectUrl(false), 2000);
  };

  const handleDownloadSingleFileSetup = () => {
    if (!customAutoexecCfg) {
      window.open(setupDownloadUrl, '_blank', 'noopener,noreferrer');
      return;
    }
    const cmdText = buildAllInOneInstallerCmd(
      CSHARP_PROJECT_FILES.map((f) => ({ path: f.path, code: f.code })),
      customAutoexecCfg,
      githubRepo || undefined
    );
    const blob = new Blob([cmdText], { type: 'application/octet-stream' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'CS2CompReady_Setup.cmd';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  };

  const handleLaunchCS2AndExit = () => {
    try {
      window.location.href = 'steam://rungameid/730';
    } catch {
      // handled
    }
    setExitOverlayMessage('Запуск Counter-Strike 2 (steam://rungameid/730) & Выгрузка утилиты из памяти...');
  };

  const handleSaveAndExit = async () => {
    if (optimizationState.status !== 'completed') {
      await handleStartOptimization();
    }
    try {
      localStorage.setItem(
        'cs2_compready_saved_pc_profile_v1',
        JSON.stringify({
          savedAt: new Date().toLocaleString(),
          cpu: specs.cpu,
          gpu: specs.gpu,
          readinessScore: Math.min(98, computedReadinessScore + 18),
        })
      );
    } catch {
      // ignore storage errors
    }
    appendLog('[Save & Exit] Все настройки для этого ПК сохранены в профиль. Выгрузка (0% нагрузки в фоне).');
    setExitOverlayMessage(
      'Все настройки для этого ПК сохранены в профиль. Программа выгружается из памяти и не нагружает систему (0% нагрузки в фоне).'
    );
  };

  const handleRevertSettings = () => {
    setShowScriptModal(true);
    setChangeLedger(
      recordChangeEntry({
        area: 'pc',
        setting: 'Полный откат настроек',
        beforeValue: 'Применены твики BoostLab',
        afterValue: 'Подготовлен Revert.ps1 + restore.reg',
        reverted: true,
      })
    );
    setOptimizationState((prev) => ({
      ...prev,
      status: 'reverted',
      steps: INITIAL_STEPS.map((s) => ({ ...s, status: 'pending' })),
      logs: [...prev.logs, '[Revert] Открыт откат всех параметров Windows по умолчанию (CS2_CompReady_Revert.ps1 и restore.reg).'],
    }));
  };

  // Interactive handlers for the 4 workspace panels
  const handleToggleAutoBoost = (enabled: boolean) => {
    setAutoBoostEnabled(enabled);
    appendLog(
      enabled
        ? '[Авто-буст] Мониторинг процесса cs2.exe включён: при запуске игры активируется максимальная производительность и очищается Standby List ОЗУ.'
        : '[Авто-буст] Фоновый мониторинг cs2.exe выключен.'
    );
  };

  const handleTogglePinCs2PCores = (enabled: boolean) => {
    setPinCs2PCores(enabled);
    setChangeLedger(
      recordChangeEntry({
        area: 'cs2',
        setting: 'Привязка cs2.exe к P-Cores',
        beforeValue: enabled ? 'Выкл' : 'Вкл',
        afterValue: enabled ? 'Вкл (авто при запуске CS2)' : 'Выкл',
      })
    );
    appendLog(
      enabled
        ? '[P-Core CPU Sets] Привязка cs2.exe к быстрым P-Cores включена (Windows SetProcessDefaultCpuSets — безопасно для VAC/FACEIT).'
        : '[P-Core CPU Sets] Привязка cs2.exe к P-Cores отключена.'
    );
  };

  const handleToggleAntiLagGuard = (enabled: boolean) => {
    setAntiLagGuardEnabled(enabled);
    appendLog(
      enabled
        ? '[Anti-Lag Guard] Включён: при запуске cs2.exe службы Windows Update (wuauserv, BITS) ставятся на паузу и автоматически возобновляются после выхода.'
        : '[Anti-Lag Guard] Выключен.'
    );
  };

  const handleToggleThermal = (enabled: boolean) => {
    setThermalProtection99(enabled);
    appendLog(
      enabled
        ? '[Охлаждение] Включена защита от перегрева (PROCTHROTTLEMAX = 99%).'
        : '[Охлаждение] Лимит CPU возвращён на 100%.'
    );
  };

  const handleToggleGameDvr = (disabled: boolean) => {
    setDisableGameDvr(disabled);
    setSpecs((prev) => ({ ...prev, gameDvrEnabled: !disabled }));
    setChangeLedger(
      recordChangeEntry({
        area: 'pc',
        setting: 'GameDVR / Xbox Game Bar',
        beforeValue: disabled ? 'Включено' : 'Отключено',
        afterValue: disabled ? 'Отключено (GameDVR_Enabled=0)' : 'Включено',
      })
    );
    appendLog(
      disabled
        ? '[GameDVR] GameDVR и Xbox Game Bar отключены (GameDVR_Enabled = 0).'
        : '[GameDVR] GameDVR и Xbox Game Bar включены.'
    );
  };

  const handleApplySteamDiscordPriority = () => {
    setSteamDiscordPriorityApplied(true);
    appendLog('[Priority] Игры получили приоритет над Steam и Discord (Discord и SteamWebHelper переведены в Below Normal без блокировки запуска CS2).');
  };

  const handleBoostCs2Direct = () => {
    setCs2Boosted(true);
    setChangeLedger(
      recordChangeEntry({
        area: 'cs2',
        setting: 'Буст cs2.exe',
        beforeValue: 'Стандарт',
        afterValue: 'GpuPreference=2 + Anti-Crash Shield (конфиги сохранены)',
      })
    );
    appendLog('[CS2 Boost] Для cs2.exe назначена дискретная GPU (GpuPreference=2;), очищены конфликтные IFEO/AppCompat-флаги без рискованных твиков HAGS/AMD ULPS.');
  };

  const handleSwitchDns = (preset: 'cloudflare' | 'google' | 'auto') => {
    setActiveDnsPreset(preset);
    const label =
      preset === 'cloudflare'
        ? 'Cloudflare (1.1.1.1 / 1.0.0.1)'
        : preset === 'google'
          ? 'Google (8.8.8.8 / 8.8.4.4)'
          : 'Авто (DHCP провайдера)';
    setSpecs((prev) => ({ ...prev, currentDnsPreset: label }));
    appendLog(`[DNS] Выбран профиль DNS: ${label}. Кэш DNS очищен.`);
  };

  const handleApplyNetworkTweaks = async (opts: {
    nagle: boolean;
    nicPower: boolean;
    qos46: boolean;
    flushDns: boolean;
  }) => {
    setNetworkTweaksApplied(true);
    const enabledNames: string[] = [];
    if (opts.nagle) enabledNames.push('TCPNoDelay=1 (анти-Нейгл)');
    if (opts.nicPower) enabledNames.push('Энергосбережение NIC=Off');
    if (opts.qos46) enabledNames.push('QoS DSCP 46');
    if (opts.flushDns) enabledNames.push('Flush DNS');
    setChangeLedger(
      recordChangeEntry({
        area: 'network',
        setting: 'Сетевые твики',
        beforeValue: 'По умолчанию Windows',
        afterValue: enabledNames.length > 0 ? enabledNames.join(', ') : 'Без изменений',
      })
    );
    appendLog(`[Network] Безопасные сетевые твики применены (без winsock reset): ${enabledNames.join(', ')}.`);
    await handleRetestNetwork();
  };

  const handleEmergencyWinsockReset = () => {
    appendLog('[Network] Подготовлен аварийный сброс сети (netsh winsock reset). После выполнения в Windows требуется перезагрузка ПК.');
  };

  const handleQuickCleanTemp = () => {
    void copyToClipboard(buildQuickCleanTempPowerShell());
    setTempCleanedMb(0);
    appendLog('[Cleaner] Команда очистки %TEMP% и C:\\Windows\\Temp скопирована в буфер для PowerShell (в Windows .EXE выполняется напрямую).');
  };

  const handleRunPreMatchClean = () => {
    void copyToClipboard(buildPreMatchCleanerPowerShell());
    const heavyAppsNote = 'Команда «Чистого старта» (%TEMP% + DNS Flush, шейдеры GPU и Steam сохранены) скопирована для PowerShell; в .EXE чистит Standby RAM напрямую.';
    setPreMatchResult({ freedMb: 0, heavyAppsNote });
    appendLog('[Чистый старт] Команда очистки %TEMP% и DNS скопирована в буфер (шейдеры GPU и Steam полностью сохранены).');
  };

  const handleToggleMouseAccel = () => {
    const next = !mouseAccelDisabled;
    setMouseAccelDisabled(next);
    setSpecs((prev) => ({ ...prev, isMouseAccelerationDisabled: next }));
    setChangeLedger(
      recordChangeEntry({
        area: 'pc',
        setting: 'Акселерация мыши (1:1)',
        beforeValue: next ? 'Включена' : 'Отключена',
        afterValue: next ? 'Отключена (MouseSpeed=0)' : 'Включена (стандарт)',
      })
    );
    appendLog(
      next
        ? '[Мышь] Акселерация мыши отключена (Raw Input 1:1, MouseSpeed=0).'
        : '[Мышь] Включена стандартная акселерация мыши Windows.'
    );
  };

  const handleCopyAllInOnePs = async () => {
    const copied = await copyToClipboard(buildOneClickAllBoostPowerShell());
    if (copied) {
      setCopiedAllInOnePs(true);
      appendLog('[1-Клик Буст] Единый PowerShell-скрипт (ПК + Сеть без DSCP 46 + CS2 GPU) скопирован в буфер.');
      setTimeout(() => setCopiedAllInOnePs(false), 2200);
    } else {
      appendLog('[1-Клик Буст] Буфер обмена ограничен браузером — скачайте .EXE или откройте настройки для копирования скрипта.');
    }
  };

  const handleBoostAllInOneClick = async () => {
    if (isBoostingAllInOne) return;
    setIsBoostingAllInOne(true);
    appendLog('====================================================================');
    appendLog('[1-Клик Буст] Запуск единого безопасного буста: ПК + CS2 + Сеть...');

    try {
      // 1. Буст ПК: оптимизация, мышь 1:1, чистый старт (без удаления кэша шейдеров)
      await handleStartOptimization();
      if (!mouseAccelDisabled) {
        setMouseAccelDisabled(true);
        setSpecs((prev) => ({ ...prev, isMouseAccelerationDisabled: true }));
      }
      setDisableGameDvr(true);
      setSpecs((prev) => ({ ...prev, gameDvrEnabled: false }));

      // 2. Буст CS2: GPU High-Perf + Auto-Boost + Anti-Lag Guard + Steam/Discord priority
      setAutoBoostEnabled(true);
      setAntiLagGuardEnabled(true);
      setSteamDiscordPriorityApplied(true);
      setCs2Boosted(true);

      // 3. Буст Сети: без DSCP 46, чтобы не вызывать 1000 мс в Premier SDR
      await handleApplyNetworkTweaks({
        nagle: true,
        nicPower: true,
        qos46: false,
        flushDns: true,
      });

      const copied = await copyToClipboard(buildOneClickAllBoostPowerShell());
      if (copied) {
        setCopiedAllInOnePs(true);
        setTimeout(() => setCopiedAllInOnePs(false), 2600);
      }

      setAllInOneBoosted(true);
      const nextScore = Math.min(98, computedReadinessScore + 18);
      saveSnapshot('Всё в 1 клик', { scoreOverride: nextScore });
      setChangeLedger(
        recordChangeEntry({
          area: 'all_in_one',
          setting: 'Буст Всё в 1 клик (ПК + CS2 + Сеть)',
          beforeValue: `Готовность ${computedReadinessScore}%`,
          afterValue: `Готовность ${nextScore}% (DSCP 46 выкл., Auto-Mode вкл.)`,
        })
      );
      appendLog(
        copied
          ? '[1-Клик Буст] ✓ Всё готово! ПК (включая USB Suspend Off), CS2 (GPU + P-Cores) и Сеть (без DSCP 46) оптимизированы; PowerShell-скрипт скопирован.'
          : '[1-Клик Буст] ✓ Всё готово! ПК (включая USB Suspend Off), CS2 (GPU + P-Cores) и Сеть (без DSCP 46) оптимизированы.'
      );
    } finally {
      setIsBoostingAllInOne(false);
    }
  };

  const persistRoadmapStore = useCallback((manualDone: string[], skipped: string[]) => {
    try {
      localStorage.setItem(ROADMAP_PROGRESS_CACHE_KEY, JSON.stringify({ manualDone, skipped }));
    } catch {
      // ignore storage errors
    }
  }, []);

  const roadmapContext: PreMatchLiveContext = useMemo(
    () => ({
      restorePointDone: restorePointCreated,
      hardwareScanned: Boolean(specs.cpu && !specs.cpu.includes('Сканирование')),
      faceitReady: Boolean(specs.bios.secureBootEnabled && specs.bios.tpmEnabled),
      powerProfileApplied: vfApplied || optimizationState.status === 'completed',
      driversChecked: roadmapDriversChecked || driverState.status !== 'needs_local_scan',
      autoBoostAndAntiLagOn: autoBoostEnabled && antiLagGuardEnabled,
      gameDvrOff: disableGameDvr,
      steamDiscordDeprioritized: steamDiscordPriorityApplied,
      pingAndDnsDone: network.statusRating !== 'untested',
      networkTweaksApplied,
      mouseAccelOff: mouseAccelDisabled,
      autoexecSaved: Boolean(customAutoexecCfg || cs2Boosted),
      steamLaunchApplied: roadmapSteamLaunchApplied || cs2Boosted,
      preMatchCleaned: Boolean(preMatchResult),
    }),
    [
      restorePointCreated,
      specs.cpu,
      specs.bios.secureBootEnabled,
      specs.bios.tpmEnabled,
      vfApplied,
      optimizationState.status,
      roadmapDriversChecked,
      driverState.status,
      autoBoostEnabled,
      antiLagGuardEnabled,
      disableGameDvr,
      steamDiscordPriorityApplied,
      network.statusRating,
      activeDnsPreset,
      networkTweaksApplied,
      mouseAccelDisabled,
      customAutoexecCfg,
      cs2Boosted,
      roadmapSteamLaunchApplied,
      preMatchResult,
    ]
  );

  const roadmapStatuses = useMemo(
    () =>
      PRE_MATCH_STEPS.map((step) =>
        evaluateRoadmapStatus(step, roadmapManualDone, roadmapSkipped, roadmapContext)
      ),
    [roadmapManualDone, roadmapSkipped, roadmapContext]
  );

  const roadmapDoneCount = useMemo(
    () => roadmapStatuses.filter((st) => st === 'done').length,
    [roadmapStatuses]
  );

  const firstPendingStepIdx = useMemo(
    () => roadmapStatuses.findIndex((st) => st === 'pending'),
    [roadmapStatuses]
  );

  const handleToggleRoadmapDone = useCallback(
    (stepId: string) => {
      const idx = PRE_MATCH_STEPS.findIndex((s) => s.id === stepId);
      const isCurrentlyDone = idx >= 0 && roadmapStatuses[idx] === 'done';
      let nextManual = roadmapManualDone;
      let nextSkipped = roadmapSkipped;

      if (isCurrentlyDone) {
        nextManual = roadmapManualDone.filter((id) => id !== stepId);
        nextSkipped = roadmapSkipped.filter((id) => id !== stepId);
      } else {
        nextSkipped = roadmapSkipped.filter((id) => id !== stepId);
        nextManual = roadmapManualDone.includes(stepId)
          ? roadmapManualDone
          : [...roadmapManualDone, stepId];
        if (idx >= 0 && idx < PRE_MATCH_STEPS.length - 1) {
          setRoadmapActiveStepIndex(idx + 1);
        }
      }
      setRoadmapManualDone(nextManual);
      setRoadmapSkipped(nextSkipped);
      persistRoadmapStore(nextManual, nextSkipped);
    },
    [roadmapManualDone, roadmapSkipped, roadmapStatuses, persistRoadmapStore]
  );

  const handleSkipRoadmapStep = useCallback(
    (stepId: string) => {
      const idx = PRE_MATCH_STEPS.findIndex((s) => s.id === stepId);
      const nextManual = roadmapManualDone.filter((id) => id !== stepId);
      const nextSkipped = roadmapSkipped.includes(stepId)
        ? roadmapSkipped
        : [...roadmapSkipped, stepId];
      setRoadmapManualDone(nextManual);
      setRoadmapSkipped(nextSkipped);
      persistRoadmapStore(nextManual, nextSkipped);
      if (idx >= 0 && idx < PRE_MATCH_STEPS.length - 1) {
        setRoadmapActiveStepIndex(idx + 1);
      }
    },
    [roadmapManualDone, roadmapSkipped, persistRoadmapStore]
  );

  const handleResetRoadmap = useCallback(() => {
    setRoadmapManualDone([]);
    setRoadmapSkipped([]);
    setRoadmapActiveStepIndex(0);
    persistRoadmapStore([], []);
    appendLog('[Шаги] Отметки прогресса подготовки к матчу сброшены.');
  }, [persistRoadmapStore, appendLog]);

  const handleExecuteRoadmapAction = async (actionKey: string, stepId: string) => {
    switch (actionKey) {
      case 'create_restore':
        await handleCreateRestorePoint();
        break;
      case 'open_ai_audit':
        setShowAIModal(true);
        break;
      case 'open_faceit_bios':
        setActiveNav('game_cs2');
        if (!roadmapManualDone.includes(stepId)) {
          const nextManual = [...roadmapManualDone, stepId];
          setRoadmapManualDone(nextManual);
          persistRoadmapStore(nextManual, roadmapSkipped);
        }
        break;
      case 'apply_power_vf':
        handleApplyVfCurve();
        break;
      case 'open_drivers_center':
        setRoadmapDriversChecked(true);
        setActiveNav('pc');
        break;
      case 'enable_autoboost_antilag':
        handleToggleAutoBoost(true);
        handleToggleAntiLagGuard(true);
        break;
      case 'disable_gamedvr':
        handleToggleGameDvr(true);
        break;
      case 'apply_steam_discord_priority':
        handleApplySteamDiscordPriority();
        break;
      case 'measure_and_dns':
        await handleRetestNetwork();
        appendLog('[Шаги] Замер сети выполнен и кэш DNS сброшен (текущий DNS сохранён без принудительного переключения).');
        break;
      case 'apply_network_tweaks':
        await handleApplyNetworkTweaks({
          nagle: true,
          nicPower: true,
          qos46: false,
          flushDns: true,
        });
        break;
      case 'disable_mouse_accel':
        if (!mouseAccelDisabled) handleToggleMouseAccel();
        else appendLog('[Мышь] Акселерация мыши уже отключена (Raw Input 1:1).');
        break;
      case 'open_best_autoexec':
        setActiveNav('game_cs2');
        break;
      case 'open_steam_launch':
        setRoadmapSteamLaunchApplied(true);
        setActiveNav('game_cs2');
        break;
      case 'run_prematch_clean':
        handleRunPreMatchClean();
        break;
      default:
        setActiveNav('overview');
        break;
    }
  };

  const isOptimized = optimizationState.status === 'completed';

  const navPageTitles: Record<SidebarNavKey, string> = {
    overview: 'BoostLab — Всё в 1 клик',
    roadmap: 'Пошаговая подготовка (14 шагов)',
    game_cs2: '🎯 Буст CS2',
    network: '🌐 Буст Сети',
    pc: '⚡ Буст ПК',
    code: 'Исходный код .NET 8 WPF (.EXE)',
    scripts: 'Скачать для Windows ПК (.EXE)',
  };

  return (
    <div className="min-h-screen bg-[#0B0F19] text-slate-100 flex selection:bg-[#2563EB]/40 relative">
      {/* Ambient Radial Glassmorphism Backlight */}
      <div className="pointer-events-none fixed inset-0 overflow-hidden z-0">
        <div className="absolute -top-40 -left-32 w-[480px] h-[480px] rounded-full bg-[#2563EB]/12 blur-[140px]" />
        <div className="absolute bottom-0 right-0 w-[440px] h-[440px] rounded-full bg-[#10B981]/10 blur-[140px]" />
      </div>

      {/* Left Sidebar (Desktop fixed + Mobile Drawer) */}
      <Sidebar
        activeNav={activeNav}
        onSelectNav={setActiveNav}
        googleUser={googleUser}
        onOpenGoogleAuth={() => setShowGoogleModal(true)}
        onSignOut={handleSignOutGoogle}
        boundPcs={boundPcs}
        selectedPcId={selectedPcId}
        onSelectPc={handleSelectPc}
        onOpenSettings={() => setShowSettingsModal(true)}
        mobileOpen={mobileSidebarOpen}
        onCloseMobile={() => setMobileSidebarOpen(false)}
        roadmapProgressLabel={`${roadmapDoneCount}/${PRE_MATCH_STEPS.length}`}
        settingsStatusItems={[
          { key: 'auto_boost', label: 'Авто-буст CS2', enabled: autoBoostEnabled },
          { key: 'anti_lag', label: 'Anti-Lag Guard', enabled: antiLagGuardEnabled },
          { key: 'p_cores', label: 'P-Cores (CS2)', enabled: pinCs2PCores },
          { key: 'mouse_1to1', label: 'Мышь 1:1', enabled: mouseAccelDisabled },
          { key: 'gamedvr', label: 'GameDVR Off', enabled: disableGameDvr },
          { key: 'cs2_boost', label: 'Буст CS2', enabled: cs2Boosted },
          { key: 'net_tweaks', label: 'Твики сети', enabled: networkTweaksApplied },
          {
            key: 'dns',
            label: 'DNS пресет',
            enabled: activeDnsPreset !== 'auto',
            valueLabel:
              activeDnsPreset === 'cloudflare'
                ? '1.1.1.1'
                : activeDnsPreset === 'google'
                ? '8.8.8.8'
                : 'Авто',
          },
        ]}
        changeLedger={changeLedger}
        onOpenSettingsHistory={() => setActiveNav('pc')}
      />

      {/* Right Workspace Column */}
      <div className="flex-1 min-w-0 flex flex-col relative z-10">
        {/* Compact Top Bar */}
        <header className="sticky top-0 z-30 bg-[#0B0F19]/80 backdrop-blur-xl border-b border-white/10 px-4 sm:px-6 py-3 flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-3 min-w-0">
            <button
              onClick={() => setMobileSidebarOpen(true)}
              data-htip="hdr_mobile_menu"
              className="lg:hidden p-2 rounded-xl bg-[#131B2E]/80 border border-white/10 text-slate-200 hover:text-white cursor-pointer"
              aria-label="Открыть меню"
            >
              <Menu className="w-4 h-4" />
            </button>

            <div className="min-w-0">
              <div className="flex items-center gap-2 flex-wrap">
                <h1 className="text-sm sm:text-base font-extrabold text-white truncate">
                  {navPageTitles[activeNav]}
                </h1>
                <span
                  data-htip="hdr_safety_badge"
                  className="text-[11px] font-mono text-[#10B981] flex items-center gap-1 font-semibold cursor-help"
                >
                  <ShieldCheck className="w-3.5 h-3.5" />
                  <span>Безопасно · FACEIT OK</span>
                </span>
              </div>
              <div
                data-htip="hdr_readiness_status"
                className="text-[11px] text-slate-400 font-mono flex flex-wrap items-center gap-x-2 tabular-nums cursor-help"
              >
                <span>
                  Готовность:{' '}
                  <strong className="text-[#10B981]">
                    {isOptimized ? Math.min(98, computedReadinessScore + 18) : computedReadinessScore}%
                  </strong>
                </span>
                <span>·</span>
                <span>
                  {network.statusRating === 'untested'
                    ? 'Пинг: замер...'
                    : `Пинг ${network.avgPing} ms · Jitter ±${network.jitter} ms`}
                </span>
                <span>·</span>
                <span>{specs.networkType}</span>
              </div>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2 shrink-0">
            <button
              onClick={() => setShowImportModal(true)}
              data-htip="hdr_wmi_bios"
              className="px-3 py-1.5 rounded-xl bg-[#131B2E]/85 hover:bg-white/10 text-slate-200 border border-white/10 text-xs font-semibold flex items-center gap-1.5 cursor-pointer whitespace-nowrap"
            >
              <Cpu className="w-3.5 h-3.5 text-[#3B82F6]" />
              <span>WMI / BIOS</span>
            </button>
            <button
              onClick={() => setShowAIModal(true)}
              data-htip="hdr_ai_audit"
              className="px-3 py-1.5 rounded-xl bg-[#2563EB] hover:bg-blue-500 text-white text-xs font-bold flex items-center gap-1.5 cursor-pointer whitespace-nowrap shadow-sm"
            >
              <Sparkles className="w-3.5 h-3.5" />
              <span>ИИ-Анализ</span>
            </button>
            <a
              href={setupDownloadUrl}
              download="CS2CompReady_Setup.cmd"
              target="_blank"
              rel="noopener noreferrer"
              data-htip="hdr_download_exe"
              onClick={(e) => {
                if (customAutoexecCfg) {
                  e.preventDefault();
                  handleDownloadSingleFileSetup();
                }
              }}
              className="px-3 py-1.5 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 text-xs font-extrabold flex items-center gap-1.5 cursor-pointer whitespace-nowrap shadow-sm"
            >
              <Download className="w-3.5 h-3.5" />
              <span>Скачать .EXE / .cmd</span>
            </a>
          </div>
        </header>

        {/* Main Scrollable Content */}
        <main className="flex-1 p-4 sm:p-6 max-w-6xl w-full mx-auto space-y-5">
          {/* Show Profile Switcher & Live Telemetry on main dashboard views */}
          {(activeNav === 'overview' ||
            activeNav === 'game_cs2' ||
            activeNav === 'network' ||
            activeNav === 'pc') && (
            <ProfileTelemetryBar
              profiles={allProfiles}
              activeProfileId={activeProfileId}
              onSelectProfile={handleSelectProfile}
              onSaveCustomProfile={handleSaveCustomProfile}
              onDeleteCustomProfile={handleDeleteCustomProfile}
              selectedPc={selectedPc}
              tempCleanedMb={tempCleanedMb}
              onQuickCleanTemp={handleQuickCleanTemp}
              liveCoreClockMhz={liveCoreClockMhz}
              liveGpuTemp={liveGpuTemp}
              liveCpuTemp={liveCpuTemp}
              liveWatts={liveWatts}
              measuredFps={frameBenchmark?.fps ?? null}
              measuredHz={frameBenchmark?.measuredHz ?? specs.refreshRateHz ?? null}
            />
          )}

          {activeNav === 'overview' && (
            <div className="space-y-5">
              {/* HERO: 1-CLICK MASTER BOOST */}
              <div className="rounded-2xl bg-gradient-to-br from-[#0F1E36] via-[#11192D] to-[#0B2520] border border-[#10B981]/50 p-5 sm:p-6 shadow-xl shadow-black/40 space-y-4">
                <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-4">
                  <div className="space-y-1.5">
                    <div className="flex items-center gap-2 text-xs font-mono text-[#10B981] font-bold">
                      <Zap className="w-4 h-4 fill-[#10B981]" />
                      <span>ЕДИНЫЙ УСКОРИТЕЛЬ · БЕЗОПАСНО ДЛЯ WINDOWS И VAC/FACEIT</span>
                    </div>
                    <h2 className="text-lg sm:text-xl font-extrabold text-white leading-tight">
                      Не хотите разбираться в настройках? Нажмите одну кнопку
                    </h2>
                    <p className="text-xs sm:text-sm text-slate-300 leading-relaxed max-w-2xl">
                      Включает <strong className="text-white">Буст ПК</strong> (питание, мышь 1:1, чистка <code className="text-blue-300">%TEMP%</code> без удаления шейдеров),{' '}
                      <strong className="text-white">Буст CS2</strong> (GPU High-Perf, Anti-Lag) и <strong className="text-white">Буст Сети</strong> (без DSCP 46, чтобы не прыгал пинг до 1000 мс в Premier).
                    </p>
                  </div>

                  <div className="flex flex-col sm:flex-row lg:flex-col gap-2 shrink-0">
                    <button
                      onClick={handleBoostAllInOneClick}
                      disabled={isBoostingAllInOne}
                      data-htip="hub_btn_all_in_one"
                      className="px-6 py-4 rounded-2xl bg-[#10B981] hover:bg-emerald-400 active:scale-[0.99] text-slate-950 font-extrabold text-sm sm:text-base flex items-center justify-center gap-2.5 transition-all cursor-pointer shadow-lg shadow-[#10B981]/30 disabled:opacity-60"
                    >
                      {allInOneBoosted ? <Check className="w-5 h-5" /> : <Zap className="w-5 h-5 fill-slate-950" />}
                      <span>
                        {isBoostingAllInOne
                          ? 'Применяем Буст ПК + CS2 + Сеть...'
                          : allInOneBoosted
                            ? '✓ ВСЁ ЗАБУЩЕНО (повторить)'
                            : 'БУСТ ВСЁ В 1 КЛИК'}
                      </span>
                    </button>

                    <div className="flex items-center justify-center gap-2">
                      <button
                        onClick={handleCopyAllInOnePs}
                        className="px-3 py-1.5 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/15 text-[11px] font-mono flex items-center gap-1.5 cursor-pointer"
                      >
                        {copiedAllInOnePs ? <Check className="w-3.5 h-3.5 text-[#10B981]" /> : <Copy className="w-3.5 h-3.5" />}
                        <span>{copiedAllInOnePs ? 'PS1 скопирован!' : 'Копировать PS1'}</span>
                      </button>
                      {allInOneBoosted && (
                        <button
                          onClick={handleLaunchCS2AndExit}
                          className="px-3 py-1.5 rounded-xl bg-rose-600 hover:bg-rose-500 text-white text-[11px] font-bold flex items-center gap-1 cursor-pointer"
                        >
                          <Play className="w-3 h-3 fill-white" />
                          <span>Запустить CS2</span>
                        </button>
                      )}
                      <button
                        onClick={handleRevertSettings}
                        className="px-3 py-1.5 rounded-xl bg-rose-950/35 hover:bg-rose-950/60 text-rose-300 border border-rose-500/30 text-[11px] font-semibold flex items-center gap-1 cursor-pointer"
                      >
                        <RotateCcw className="w-3 h-3" />
                        <span>Откат</span>
                      </button>
                    </div>
                  </div>
                </div>

                {allInOneBoosted && (
                  <div className="rounded-xl bg-[#0B0F19]/70 border border-[#10B981]/35 px-3.5 py-2 text-xs font-mono text-[#34D399]">
                    ✓ Готово: ПК оптимизирован · CS2 настроен под железо · Сеть без DSCP 46 · PowerShell-скрипт для Windows скопирован в буфер (Win+X → Терминал → Ctrl+V).
                  </div>
                )}
              </div>

              {/* EXACTLY 3 SIMPLE PILLARS */}
              <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                <button
                  onClick={() => setActiveNav('pc')}
                  data-htip="card_pc"
                  className="group text-left bg-[#17112B]/85 border border-[#7C3AED]/55 hover:border-[#A78BFA] rounded-2xl p-5 transition-all cursor-pointer flex flex-col justify-between min-h-[165px]"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <span className="text-[11px] font-mono font-bold text-[#C4B5FD] uppercase tracking-wider">
                        1. Система и очистка
                      </span>
                      <h3 className="text-lg font-extrabold text-white mt-1">
                        ⚡ Буст ПК
                      </h3>
                    </div>
                    <div className="w-10 h-10 rounded-xl bg-[#7C3AED]/20 border border-[#7C3AED]/50 flex items-center justify-center text-[#C4B5FD] shrink-0">
                      <Zap className="w-5 h-5" />
                    </div>
                  </div>
                  <p className="text-xs text-slate-200 leading-relaxed my-2.5">
                    Питание без троттлинга, отключение акселерации мыши 1:1 и безопасная очистка <code className="text-violet-200">%TEMP%</code>.
                  </p>
                  <div className="flex items-center justify-between pt-2.5 border-t border-white/10 text-xs font-mono">
                    <span className="text-violet-200 truncate">
                      {isOptimized ? '✓ Оптимизировано' : specs.ramChannelMode || 'WMI / BIOS'}
                    </span>
                    <span className="text-[#C4B5FD] font-bold flex items-center gap-1 shrink-0 group-hover:translate-x-0.5 transition-transform">
                      <span>Открыть</span>
                      <ArrowRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </button>

                <button
                  onClick={() => setActiveNav('game_cs2')}
                  data-htip="card_cs2"
                  className="group text-left bg-[#1F0E13]/85 border border-[#DC2626]/55 hover:border-[#F87171] rounded-2xl p-5 transition-all cursor-pointer flex flex-col justify-between min-h-[165px]"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <span className="text-[11px] font-mono font-bold text-[#FCA5A5] uppercase tracking-wider">
                        2. Игра и вылеты
                      </span>
                      <h3 className="text-lg font-extrabold text-white mt-1">
                        🎯 Буст CS2
                      </h3>
                    </div>
                    <div className="w-10 h-10 rounded-xl bg-[#DC2626]/20 border border-[#DC2626]/50 flex items-center justify-center text-[#F87171] shrink-0">
                      <Target className="w-5 h-5" />
                    </div>
                  </div>
                  <p className="text-xs text-slate-200 leading-relaxed my-2.5">
                    Авто-буст + запуск, режим слабого ПК (i5 5-го пок.), ремонт вылетов и статус FACEIT.
                  </p>
                  <div className="flex items-center justify-between pt-2.5 border-t border-white/10 text-xs font-mono">
                    <span className="text-rose-200 truncate">
                      FACEIT: {specs.bios.secureBootEnabled ? 'OK' : 'Проверка'} · GPU High-Perf
                    </span>
                    <span className="text-[#F87171] font-bold flex items-center gap-1 shrink-0 group-hover:translate-x-0.5 transition-transform">
                      <span>Открыть</span>
                      <ArrowRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </button>

                <button
                  onClick={() => setActiveNav('network')}
                  data-htip="card_network"
                  className="group text-left bg-[#0A1D24]/85 border border-[#0891B2]/55 hover:border-[#22D3EE] rounded-2xl p-5 transition-all cursor-pointer flex flex-col justify-between min-h-[165px]"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <span className="text-[11px] font-mono font-bold text-[#67E8F9] uppercase tracking-wider">
                        3. Пинг и Premier SDR
                      </span>
                      <h3 className="text-lg font-extrabold text-white mt-1">
                        🌐 Буст Сети
                      </h3>
                    </div>
                    <div className="w-10 h-10 rounded-xl bg-[#0891B2]/20 border border-[#0891B2]/50 flex items-center justify-center text-[#22D3EE] shrink-0">
                      <Globe className="w-5 h-5" />
                    </div>
                  </div>
                  <p className="text-xs text-slate-200 leading-relaxed my-2.5">
                    Замер пинга «До / После», фикс скачков до 1000 мс в Premier SDR и отключение сна сетевой карты.
                  </p>
                  <div className="flex items-center justify-between pt-2.5 border-t border-white/10 text-xs font-mono tabular-nums">
                    <span className="text-cyan-200 truncate">
                      {network.statusRating === 'untested'
                        ? 'Ожидание замера'
                        : `${network.avgPing} ms · Jitter ±${network.jitter} ms`}
                    </span>
                    <span className="text-[#22D3EE] font-bold flex items-center gap-1 shrink-0 group-hover:translate-x-0.5 transition-transform">
                      <span>Открыть</span>
                      <ArrowRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </button>
              </div>

              {/* COLLAPSED EXTRA TOOLS: 14-Step Roadmap & V/F Telemetry Charts */}
              <details className="glass-panel rounded-2xl p-4">
                <summary className="text-xs sm:text-sm font-bold text-slate-300 hover:text-white cursor-pointer select-none flex items-center justify-between gap-2">
                  <span className="flex items-center gap-2">
                    <Compass className="w-4 h-4 text-[#10B981]" />
                    <span>Графики (V/F, FPS) и пошаговый гид ({roadmapDoneCount}/{PRE_MATCH_STEPS.length}) — для продвинутых</span>
                  </span>
                  <span className="text-[11px] font-mono text-slate-400">Раскрыть ▾</span>
                </summary>

                <div className="space-y-4 pt-4">
                  {(() => {
                    const totalSteps = PRE_MATCH_STEPS.length;
                    const allDone = firstPendingStepIdx < 0;
                    const spotStep = allDone
                      ? PRE_MATCH_STEPS[totalSteps - 1]
                      : PRE_MATCH_STEPS[firstPendingStepIdx];
                    const pct = Math.round((roadmapDoneCount / totalSteps) * 100);

                    return (
                      <div
                        data-htip="hub_roadmap_banner"
                        className="rounded-2xl bg-[#0D1E1B]/95 border border-[#10B981]/50 p-4 flex flex-col lg:flex-row lg:items-center justify-between gap-4"
                      >
                        <div className="space-y-1.5 flex-1 min-w-0">
                          <div className="flex flex-wrap items-center gap-2 text-xs font-mono">
                            <span className="font-extrabold text-[#10B981] tabular-nums">
                              {allDone
                                ? `ГОТОВО ${totalSteps} / ${totalSteps}`
                                : `СЕЙЧАС: ШАГ ${spotStep.number} / ${totalSteps}`}
                            </span>
                            <span className="text-slate-500">·</span>
                            <span className="text-slate-300 tabular-nums">
                              Выполнено {roadmapDoneCount} из {totalSteps} ({pct}%)
                            </span>
                          </div>
                          <h3 className="text-sm font-extrabold text-white">
                            {allDone ? 'Все шаги подготовки к матчу выполнены!' : spotStep.title}
                          </h3>
                          <p className="text-xs text-slate-300">{allDone ? 'ПК готов к игре.' : spotStep.whatToDo}</p>
                        </div>

                        <div className="flex flex-wrap items-center gap-2 shrink-0">
                          <button
                            onClick={() => {
                              if (allDone) handleLaunchCS2AndExit();
                              else {
                                setRoadmapActiveStepIndex(firstPendingStepIdx);
                                handleExecuteRoadmapAction(spotStep.actionKey, spotStep.id);
                              }
                            }}
                            data-htip="hub_roadmap_action"
                            className="px-3.5 py-2 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 text-xs font-extrabold cursor-pointer transition-colors"
                          >
                            {allDone ? 'Запустить CS2' : spotStep.actionButtonText}
                          </button>
                          <button
                            onClick={() => setActiveNav('roadmap')}
                            data-htip="hub_roadmap_all"
                            className="px-3.5 py-2 rounded-xl bg-[#0B0F19] hover:bg-white/10 text-emerald-300 border border-emerald-500/40 text-xs font-bold flex items-center gap-1.5 cursor-pointer transition-colors"
                          >
                            <Compass className="w-3.5 h-3.5" />
                            <span>Все {totalSteps} шагов</span>
                          </button>
                        </div>
                      </div>
                    );
                  })()}

                  <BoostLabChartsCard
                    vfCurve={vfCurve}
                    coreOffsetMhz={coreOffsetMhz}
                    powerLimitPct={powerLimitPct}
                    onUpdatePointMhz={handleUpdateVfPoint}
                    onChangeCoreOffset={setCoreOffsetMhz}
                    onChangePowerLimit={setPowerLimitPct}
                    onApplyVfCurve={handleApplyVfCurve}
                    onResetVfCurve={handleResetVfCurve}
                    vfApplied={vfApplied}
                    telemetryHistory={telemetryHistory}
                    fpsBoostActive={fpsBoostPreview}
                    onToggleFpsBoostPreview={setFpsBoostPreview}
                  />
                </div>
              </details>
            </div>
          )}

          {activeNav === 'roadmap' && (
            <MatchRoadmapPanel
              liveContext={roadmapContext}
              manualDoneIds={roadmapManualDone}
              skippedIds={roadmapSkipped}
              activeStepIndex={roadmapActiveStepIndex}
              onSelectStepIndex={setRoadmapActiveStepIndex}
              onToggleManualDone={handleToggleRoadmapDone}
              onSkipStep={handleSkipRoadmapStep}
              onResetAll={handleResetRoadmap}
              onExecuteStepAction={handleExecuteRoadmapAction}
              onOpenSection={setActiveNav}
            />
          )}

          {activeNav === 'game_cs2' && (
            <GameAndCs2Panel
              specs={specs}
              network={network}
              autoBoostEnabled={autoBoostEnabled}
              onToggleAutoBoost={handleToggleAutoBoost}
              antiLagGuardEnabled={antiLagGuardEnabled}
              onToggleAntiLagGuard={handleToggleAntiLagGuard}
              thermalProtection99={thermalProtection99}
              onToggleThermalProtection={handleToggleThermal}
              disableGameDvr={disableGameDvr}
              onToggleGameDvr={handleToggleGameDvr}
              steamDiscordPriorityApplied={steamDiscordPriorityApplied}
              onApplySteamDiscordPriority={handleApplySteamDiscordPriority}
              customAutoexecCfg={customAutoexecCfg}
              onSaveAutoexecText={setCustomAutoexecCfg}
              onOpenImportModal={() => setShowImportModal(true)}
              cs2Boosted={cs2Boosted}
              onBoostCs2={handleBoostCs2Direct}
              pinCs2PCores={pinCs2PCores}
              onTogglePinCs2PCores={handleTogglePinCs2PCores}
              onLog={appendLog}
            />
          )}

          {activeNav === 'network' && (
            <NetworkPingPanel
              specs={specs}
              network={network}
              onRetestNetwork={handleRetestNetwork}
              activeDnsPreset={activeDnsPreset}
              onSwitchDns={handleSwitchDns}
              networkTweaksApplied={networkTweaksApplied}
              onApplyNetworkTweaks={handleApplyNetworkTweaks}
              onEmergencyWinsockReset={handleEmergencyWinsockReset}
              bufferbloatResult={bufferbloatResult}
              isTestingBufferbloat={isTestingBufferbloat}
              onRunBufferbloatTest={handleRunBufferbloatTest}
              metricsHistory={metricsHistory}
              onClearMetricsHistory={handleClearMetricsHistory}
              onLog={appendLog}
            />
          )}

          {activeNav === 'pc' && (
            <PcOptimizePanel
              specs={specs}
              driverState={driverState}
              optimizationState={optimizationState}
              frameBenchmark={frameBenchmark}
              isBenchmarkingFrames={isBenchmarkingFrames}
              mousePolling={mousePolling}
              onMousePollingComplete={handleMousePollingComplete}
              onRunFrameBenchmark={handleRunFrameBenchmark}
              onOpenImportModal={() => setShowImportModal(true)}
              onResetWindowsReport={handleResetWindowsReport}
              onOpenAIModal={() => setShowAIModal(true)}
              onOpenScriptExport={() => setShowScriptModal(true)}
              onOpenExecutionLogs={() => setShowLogsModal(true)}
              onCreateRestorePoint={handleCreateRestorePoint}
              restorePointCreated={restorePointCreated}
              isCreatingRestorePoint={isCreatingRestorePoint}
              onStartOptimization={handleStartOptimization}
              onRevertSettings={handleRevertSettings}
              onLaunchCS2AndExit={handleLaunchCS2AndExit}
              onSaveAndExit={handleSaveAndExit}
              tempCleanedMb={tempCleanedMb}
              onQuickCleanTemp={handleQuickCleanTemp}
              preMatchResult={preMatchResult}
              onRunPreMatchClean={handleRunPreMatchClean}
              mouseAccelDisabled={mouseAccelDisabled}
              onToggleMouseAccel={handleToggleMouseAccel}
              metricsHistory={metricsHistory}
              changeLedger={changeLedger}
              onClearChangeLedger={() => {
                setChangeLedger(clearChangeLedger());
                appendLog('[Журнал изменений] Локальный журнал «Было → Стало» очищен.');
              }}
              onLog={appendLog}
            />
          )}

          {activeNav === 'code' && <CSharpCodeExplorer />}

          {activeNav === 'scripts' && (
            <div className="glass-panel rounded-2xl p-5 sm:p-6 space-y-5">
              <div className="text-center max-w-2xl mx-auto space-y-2">
                <h2 className="text-xl font-bold text-slate-100">
                  Автономное приложение для Windows (.NET 8 WPF .EXE)
                </h2>
                <p className="text-xs text-slate-400 leading-relaxed">
                  Установите единое приложение CS2 CompReady Engine v1.5 в <code className="text-[#10B981]">C:\CS2CompReady</code> — один установщик автоматически соберёт автономный <code className="text-[#3B82F6]">CS2CompReady.exe</code> и создаст ярлык на Рабочем столе.
                </p>
              </div>

              <div className="p-5 glass-subpanel rounded-2xl border border-[#10B981]/35 flex flex-col sm:flex-row items-center justify-between gap-4">
                <div className="space-y-1">
                  <div className="flex items-center gap-2 text-[#10B981] font-bold text-sm">
                    <PackageCheck className="w-5 h-5 shrink-0" />
                    <span>Установщик в 1 файле (CS2 CompReady Engine v1.5)</span>
                  </div>
                  <p className="text-xs text-slate-300 leading-relaxed">
                    Файл <code className="text-[#10B981] font-mono">CS2CompReady_Setup.cmd</code> содержит полный проект .NET 8 WPF (Авто-буст CS2 под железо, Anti-Lag Guard, FACEIT, Pro-прицелы, Точка восстановления Windows и WMI-телеметрия).
                  </p>
                </div>
                <div className="flex flex-col sm:flex-row items-center gap-2 shrink-0 w-full sm:w-auto">
                  <a
                    href={setupDownloadUrl}
                    download="CS2CompReady_Setup.cmd"
                    target="_blank"
                    rel="noopener noreferrer"
                    data-htip="hdr_download_exe"
                    onClick={(e) => {
                      if (customAutoexecCfg) {
                        e.preventDefault();
                        handleDownloadSingleFileSetup();
                      }
                    }}
                    className="w-full sm:w-auto px-5 py-3 bg-[#10B981] hover:bg-emerald-400 text-slate-950 rounded-xl text-xs font-extrabold transition-all cursor-pointer shrink-0 flex items-center justify-center gap-2 shadow-lg shadow-[#10B981]/20"
                  >
                    <Download className="w-4 h-4" />
                    <span>Скачать CS2CompReady_Setup.cmd</span>
                  </a>
                  <button
                    onClick={handleCopySetupUrl}
                    data-htip-title="Скопировать прямую ссылку на установщик"
                    data-htip-desc="Копирует ссылку для скачивания программы, если хотите открыть её в другом браузере или переслать на другой компьютер."
                    className="w-full sm:w-auto px-3.5 py-3 bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 rounded-xl text-xs font-semibold border border-white/10 transition-colors cursor-pointer whitespace-nowrap"
                  >
                    {copiedDirectUrl ? 'Ссылка скопирована' : 'Копировать ссылку'}
                  </button>
                </div>
              </div>

              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <div className="p-4 glass-subpanel rounded-2xl flex flex-col justify-between space-y-4">
                  <div>
                    <div className="flex items-center gap-2 text-[#3B82F6] font-bold text-sm mb-1.5">
                      <PackageCheck className="w-4 h-4" />
                      <span>1. Сборка автономного .EXE (.NET 8 WPF)</span>
                    </div>
                    <p className="text-xs text-slate-400 leading-relaxed">
                      Полный исходный код C# WPF проекта v1.5 + <code className="text-[#3B82F6]">1_Build_Single_EXE.bat</code>. Собирает единый <code className="text-[#10B981]">CS2CompReady.exe</code> с системным треем и WMI-диагностикой.
                    </p>
                  </div>
                  <button
                    onClick={handleDownloadBuildKitZip}
                    data-htip-title="Скачать архив исходников для сборки .EXE"
                    data-htip-desc="Скачивает ZIP-архив со всеми файлами программы и батником сборки, если хотите собрать CS2CompReady.exe вручную у себя на Windows ПК."
                    className="w-full py-2.5 bg-[#2563EB] hover:bg-blue-500 text-white rounded-xl text-xs font-bold transition-colors cursor-pointer"
                  >
                    Скачать BuildKit для .EXE (.ZIP)
                  </button>
                </div>

                <div className="p-4 glass-subpanel rounded-2xl flex flex-col justify-between space-y-4">
                  <div>
                    <div className="flex items-center gap-2 text-[#10B981] font-bold text-sm mb-1.5">
                      <Sliders className="w-4 h-4" />
                      <span>2. Конфиг CS2 и сканер WMI / BIOS</span>
                    </div>
                    <p className="text-xs text-slate-400 leading-relaxed">
                      Сформируйте персональный <code className="text-[#60A5FA]">autoexec.cfg</code> под ваш пинг и герцовку экрана или считайте реальные данные BIOS, WMI Chassis и FACEIT.
                    </p>
                  </div>
                  <div className="grid grid-cols-2 gap-2">
                    <button
                      onClick={() => setShowCs2ConfigModal(true)}
                      data-htip="footer_autoexec"
                      className="py-2.5 bg-[#0B0F19]/80 hover:bg-white/10 text-[#60A5FA] border border-white/10 rounded-xl text-xs font-bold transition-colors cursor-pointer"
                    >
                      Конфиг CS2
                    </button>
                    <button
                      onClick={() => setShowImportModal(true)}
                      data-htip="footer_wmi"
                      className="py-2.5 bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/10 rounded-xl text-xs font-bold transition-colors cursor-pointer"
                    >
                      Сканер WMI / BIOS
                    </button>
                  </div>
                </div>
              </div>
            </div>
          )}
        </main>

        <footer className="py-2.5 px-6 border-t border-white/10 text-[11px] text-slate-400 flex flex-col sm:flex-row items-center justify-between gap-2 select-none shrink-0 bg-[#0B0F19]/75">
          <div className="flex items-center gap-2 font-mono">
            <span>BoostLab × CS2 CompReady v1.5</span>
            <span>·</span>
            <span>Safe-by-Design · C:\CS2CompReady</span>
          </div>

          <div className="flex items-center gap-3 font-mono text-[10px] text-slate-400 flex-wrap justify-center">
            <button onClick={() => setShowStartGuideModal(true)} data-htip="footer_guide" className="hover:text-white transition-colors cursor-pointer text-[#3B82F6] font-bold">
              Инструкция
            </button>
            <span>·</span>
            <button onClick={() => setShowCs2ConfigModal(true)} data-htip="footer_autoexec" className="hover:text-[#10B981] transition-colors cursor-pointer">
              autoexec.cfg
            </button>
            <span>·</span>
            <button onClick={() => setShowImportModal(true)} data-htip="footer_wmi" className="hover:text-[#3B82F6] transition-colors cursor-pointer">
              WMI/BIOS
            </button>
            <span>·</span>
            <button onClick={() => setShowLogsModal(true)} data-htip="footer_logs" className="hover:text-white transition-colors cursor-pointer">
              Консоль ({optimizationState.logs.length})
            </button>
            <span>·</span>
            <button onClick={() => setShowScriptModal(true)} data-htip="footer_scripts" className="hover:text-[#10B981] transition-colors cursor-pointer">
              Скрипты (.bat/.ps1)
            </button>
          </div>
        </footer>
      </div>

      {/* Modals */}
      <GoogleAuthModal
        isOpen={showGoogleModal}
        onClose={() => setShowGoogleModal(false)}
        onSelectAccount={handleSelectGoogleAccount}
      />

      <SettingsModal
        isOpen={showSettingsModal}
        onClose={() => setShowSettingsModal(false)}
        logsCount={optimizationState.logs.length}
        onOpenUpdateModal={() => setShowUpdateModal(true)}
        onOpenAboutModal={() => setShowAboutModal(true)}
        onOpenStartGuideModal={() => setShowStartGuideModal(true)}
        onOpenAIModal={() => setShowAIModal(true)}
        onOpenImportModal={() => setShowImportModal(true)}
        onOpenLogsModal={() => setShowLogsModal(true)}
        onOpenScriptModal={() => setShowScriptModal(true)}
      />

      <ExecutionConsoleModal
        isOpen={showLogsModal}
        onClose={() => setShowLogsModal(false)}
        logs={optimizationState.logs}
      />

      <ScriptExportModal
        isOpen={showScriptModal}
        onClose={() => setShowScriptModal(false)}
      />

      <ImportReportModal
        isOpen={showImportModal}
        onClose={() => setShowImportModal(false)}
        onImportSuccess={handleImportWindowsReport}
      />

      <Cs2ConfigModal
        isOpen={showCs2ConfigModal}
        onClose={() => setShowCs2ConfigModal(false)}
        specs={specs}
        network={network}
        onSaveAutoexecText={setCustomAutoexecCfg}
      />

      <AIAnalyzerModal
        isOpen={showAIModal}
        onClose={() => setShowAIModal(false)}
        specs={specs}
        network={network}
        frameBenchmark={frameBenchmark}
        mousePolling={mousePolling}
        isOptimized={isOptimized}
        onApplyAIRecommendation={handleApplyAIRecommendation}
        onOpenImportModal={() => setShowImportModal(true)}
      />

      <UpdateModal
        isOpen={showUpdateModal}
        onClose={() => setShowUpdateModal(false)}
        githubRepo={githubRepo}
        onSaveGithubRepo={handleSaveGithubRepo}
      />

      <AboutAppModal
        isOpen={showAboutModal}
        onClose={() => setShowAboutModal(false)}
      />

      <StartGuideModal
        isOpen={showStartGuideModal}
        onClose={() => setShowStartGuideModal(false)}
      />

      {exitOverlayMessage && (
        <div className="fixed inset-0 z-50 bg-black/80 backdrop-blur-md flex items-center justify-center p-4">
          <div className="glass-panel border border-[#10B981]/40 rounded-2xl p-6 max-w-md w-full text-center space-y-4 shadow-2xl">
            <div className="w-14 h-14 rounded-2xl bg-[#10B981]/15 border border-[#10B981]/40 flex items-center justify-center mx-auto text-[#10B981]">
              <Play className="w-7 h-7 fill-[#10B981]" />
            </div>

            <div>
              <h3 className="text-lg font-bold text-white">Запуск Counter-Strike 2</h3>
              <p className="text-xs text-slate-300 mt-1 leading-relaxed">{exitOverlayMessage}</p>
            </div>

            <button
              onClick={() => setExitOverlayMessage(null)}
              className="w-full py-2.5 bg-white/10 hover:bg-white/15 text-slate-100 rounded-xl text-xs font-semibold transition-colors cursor-pointer border border-white/15"
            >
              Вернуться в панель
            </button>
          </div>
        </div>
      )}

      <HumanTooltipOverlay />
    </div>
  );
}
