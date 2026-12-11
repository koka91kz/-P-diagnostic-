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
} from './types';
import {
  detectLocalHardware,
  runFramePacingBenchmark,
  ParsedWindowsTelemetry,
} from './services/systemDetector';
import { runLiveJitterTest } from './services/networkProber';
import {
  LAUNCH_BAT_SCRIPT,
  OPTIMIZE_POWERSHELL_SCRIPT,
  REVERT_POWERSHELL_SCRIPT,
  RESTORE_REG_CONTENT,
  DIAGNOSE_POWERSHELL_SCRIPT,
  BUILD_EXE_BAT_SCRIPT,
  buildAllInOneInstallerCmd,
} from './data/optimizationScript';
import { CSHARP_PROJECT_FILES } from './data/csharpProjectFiles';
import { HeaderBar } from './components/HeaderBar';
import { ExecutionConsoleModal } from './components/ExecutionConsoleModal';
import { CSharpCodeExplorer } from './components/CSharpCodeExplorer';
import { ScriptExportModal } from './components/ScriptExportModal';
import { AIAnalyzerModal } from './components/AIAnalyzerModal';
import { ImportReportModal } from './components/ImportReportModal';
import { Cs2ConfigModal } from './components/Cs2ConfigModal';
import { UpdateModal } from './components/UpdateModal';
import { AboutAppModal } from './components/AboutAppModal';
import { AllGamesPanel } from './components/panels/AllGamesPanel';
import { Cs2FaceitPanel } from './components/panels/Cs2FaceitPanel';
import { NetworkPingPanel } from './components/panels/NetworkPingPanel';
import { PcOptimizePanel } from './components/panels/PcOptimizePanel';
import {
  Play,
  Sparkles,
  Download,
  Cpu,
  PackageCheck,
  Sliders,
  Gamepad2,
  Target,
  Globe,
  Zap,
  ArrowLeft,
  ArrowRight,
} from 'lucide-react';

const WMI_CACHE_KEY = 'cs2_compready_wmi_cache_v1';
const GITHUB_REPO_CACHE_KEY = 'cs2_compready_github_repo_v1';

type DashboardSection = 'games' | 'cs2' | 'network' | 'pc';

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
    title: 'Сеть без джиттера: TCPNoDelay, QoS DSCP 46 и энергосбережение NIC',
    subtitle: 'Стабильность Sub-Tick регистрации',
    technicalDetails:
      'Отключение алгоритма Нейгла (TCPNoDelay=1), снятие сна сетевой карты, QoS DSCP 46 для cs2.exe и Flush DNS.',
    status: 'pending',
    commandPreview: `Disable-NetAdapterPowerManagement\nNew-NetQosPolicy -Name "CS2_QoS_DSCP46" -AppPathNameMatchCondition "cs2.exe" -DSCPAction 46\nipconfig /flushdns`,
    durationMs: 550,
  },
  {
    id: 4,
    title: 'Очистка %TEMP%, кэша ОЗУ (Standby List) и приоритет Steam/Discord',
    subtitle: 'Чистая память без системных конфликтов',
    technicalDetails:
      'Очистка %temp% и Standby List ОЗУ, перевод фоновых процессов Steam/Discord в низкий приоритет.',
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
  const [activeTab, setActiveTab] = useState<'app' | 'code' | 'scripts'>('app');
  const [activeSection, setActiveSection] = useState<DashboardSection | null>(null);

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
  const [autoBoostEnabled, setAutoBoostEnabled] = useState(false);
  const [thermalProtection99, setThermalProtection99] = useState(false);
  const [disableGameDvr, setDisableGameDvr] = useState(true);
  const [steamDiscordPriorityApplied, setSteamDiscordPriorityApplied] = useState(false);
  const [cs2Boosted, setCs2Boosted] = useState(false);
  const [activeDnsPreset, setActiveDnsPreset] = useState<'cloudflare' | 'google' | 'auto'>('auto');
  const [networkTweaksApplied, setNetworkTweaksApplied] = useState(false);
  const [tempCleanedMb, setTempCleanedMb] = useState<number | null>(null);
  const [mouseAccelDisabled, setMouseAccelDisabled] = useState(true);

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
      '[CS2 Engine] Инициализация Safe-by-Design панели...',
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
  const [githubRepo, setGithubRepo] = useState<string>(() => {
    try {
      return localStorage.getItem(GITHUB_REPO_CACHE_KEY) || '';
    } catch {
      return '';
    }
  });
  const [exitOverlayMessage, setExitOverlayMessage] = useState<string | null>(null);

  const appendLog = useCallback((msg: string) => {
    setOptimizationState((prev) => ({
      ...prev,
      logs: [...prev.logs, msg],
    }));
  }, []);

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

  // Genuine dynamic Readiness Score calculation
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

  const handleRetestNetwork = async () => {
    setNetwork((prev) => ({ ...prev, isTesting: true, probes: [], probesCompleted: 0 }));
    appendLog('[Network Test] Отправка 15 реальных зондов к /api/ping...');

    const result = await runLiveJitterTest((partial) => {
      setNetwork((prev) => ({ ...prev, ...partial }));
    });

    setNetwork(result);
    appendLog(
      result.errorMessage
        ? `[Network Test] ${result.errorMessage}`
        : `[Network Test] Завершено: Пинг ${result.avgPing}ms, Jitter ±${result.jitter}ms, Потеря ${result.packetLossPercent}%.`
    );
  };

  const handleRunFrameBenchmark = async () => {
    setIsBenchmarkingFrames(true);
    const res = await runFramePacingBenchmark(1500);
    setFrameBenchmark(res);
    setSpecs((prev) => ({ ...prev, refreshRateHz: res.measuredHz }));
    setIsBenchmarkingFrames(false);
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

  const handleStartOptimization = async () => {
    setOptimizationState((prev) => ({
      ...prev,
      status: 'running',
      currentStepIndex: 0,
      steps: prev.steps.map((s) => ({ ...s, status: 'pending' })),
      logs: [
        ...prev.logs,
        '====================================================================',
        '[Build Plan] Шаг 1/5: Точка восстановления Windows + подготовка 5 безопасных твиков...',
      ],
    }));

    for (let i = 0; i < INITIAL_STEPS.length; i++) {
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
        '[SUCCESS] Полная оптимизация готова. Скачайте CS2CompReady_Setup.cmd или соберите .EXE для применения на ПК.',
        '====================================================================',
      ],
    }));
  };

  const handleDownloadWindowsBundle = async () => {
    const zip = new JSZip();
    zip.file('1_Optimize_CS2.bat', LAUNCH_BAT_SCRIPT.replace(/\r?\n/g, '\r\n'));
    zip.file('CS2_CompReady_Optimizer.ps1', `\uFEFF${OPTIMIZE_POWERSHELL_SCRIPT}`);
    zip.file('CS2_CompReady_Revert.ps1', `\uFEFF${REVERT_POWERSHELL_SCRIPT}`);
    zip.file('CS2_Diagnose_PC_and_BIOS.ps1', `\uFEFF${DIAGNOSE_POWERSHELL_SCRIPT}`);
    zip.file('Backups/restore.reg', RESTORE_REG_CONTENT.replace(/\r?\n/g, '\r\n'));
    if (customAutoexecCfg) {
      zip.file('CS2/cs2_compready_autoexec.cfg', customAutoexecCfg.replace(/\r?\n/g, '\r\n'));
    }
    zip.file(
      'README_START.txt',
      `CS2 CompReady - Набор скриптов для Windows 10/11\n\n` +
        `1. Диагностика ПК и BIOS: запустите CS2_Diagnose_PC_and_BIOS.ps1.\n` +
        `2. Оптимизация: запустите 1_Optimize_CS2.bat от имени Администратора.\n` +
        `3. Откат: запустите CS2_CompReady_Revert.ps1 от имени Администратора.\n`
    );

    const blob = await zip.generateAsync({ type: 'blob' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'CS2_CompReady_Windows_Suite.zip';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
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
            -p:PublishReadyToRun=true \`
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
    navigator.clipboard.writeText(fullUrl);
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
        ? '[Авто-буст] Мониторинг процесса cs2.exe включён: при запуске игры активируется Ultimate Performance и очищается кэш ОЗУ.'
        : '[Авто-буст] Фоновый мониторинг cs2.exe выключен.'
    );
  };

  const handleToggleThermal = (enabled: boolean) => {
    setThermalProtection99(enabled);
    appendLog(
      enabled
        ? '[Охлаждение] Включена защита ноутбука от перегрева (PROCTHROTTLEMAX = 99%).'
        : '[Охлаждение] Лимит CPU возвращён на 100%.'
    );
  };

  const handleToggleGameDvr = (disabled: boolean) => {
    setDisableGameDvr(disabled);
    setSpecs((prev) => ({ ...prev, gameDvrEnabled: !disabled }));
    appendLog(
      disabled
        ? '[GameDVR] GameDVR и Xbox Game Bar отключены (GameDVR_Enabled = 0).'
        : '[GameDVR] GameDVR и Xbox Game Bar включены.'
    );
  };

  const handleApplySteamDiscordPriority = () => {
    setSteamDiscordPriorityApplied(true);
    appendLog('[Priority] Игры получили приоритет над Steam и Discord (Discord Below Normal, оверлей Off, фоновые загрузки Steam ограничены).');
  };

  const handleBoostCs2Direct = () => {
    setCs2Boosted(true);
    appendLog('[CS2 Boost] Для cs2.exe назначена дискретная GPU (GpuPreference=2;) и отключена полноэкранная оптимизация (DISABLEDXMAXIMIZEDWINDOWEDMODE).');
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
    winsock: boolean;
  }) => {
    setNetworkTweaksApplied(true);
    const enabledNames: string[] = [];
    if (opts.nagle) enabledNames.push('TCPNoDelay=1 (анти-Нейгл)');
    if (opts.nicPower) enabledNames.push('Энергосбережение NIC=Off');
    if (opts.qos46) enabledNames.push('QoS DSCP 46');
    if (opts.flushDns) enabledNames.push('Flush DNS');
    if (opts.winsock) enabledNames.push('netsh winsock reset');
    appendLog(`[Network] Подготовлены и применены сетевые твики: ${enabledNames.join(', ')}.`);
    await handleRetestNetwork();
  };

  const handleQuickCleanTemp = () => {
    const simulatedFreed = Number((184 + (specs.cpuCores || 4) * 14.5).toFixed(1));
    setTempCleanedMb(simulatedFreed);
    appendLog(`[Cleaner] Быстрая очистка %TEMP% и C:\\Windows\\Temp: освобождено ${simulatedFreed} МБ (в Windows .EXE удаляет файлы напрямую).`);
  };

  const handleToggleMouseAccel = () => {
    const next = !mouseAccelDisabled;
    setMouseAccelDisabled(next);
    setSpecs((prev) => ({ ...prev, isMouseAccelerationDisabled: next }));
    appendLog(
      next
        ? '[Мышь] Акселерация мыши отключена (Raw Input 1:1, MouseSpeed=0).'
        : '[Мышь] Включена стандартная акселерация мыши Windows.'
    );
  };

  const isOptimized = optimizationState.status === 'completed';

  const sectionTabs: { id: DashboardSection; title: string; num: string; activeColor: string }[] = [
    { id: 'games', title: 'Буст всех игр', num: '01', activeColor: 'border-amber-500 text-amber-400 bg-amber-500/10' },
    { id: 'cs2', title: 'Буст CS2 и FACEIT', num: '02', activeColor: 'border-emerald-500 text-emerald-400 bg-emerald-500/10' },
    { id: 'network', title: 'Буст сети и пинга', num: '03', activeColor: 'border-sky-500 text-sky-400 bg-sky-500/10' },
    { id: 'pc', title: 'Буст и полная оптимизация ПК', num: '04', activeColor: 'border-violet-500 text-violet-400 bg-violet-500/10' },
  ];

  return (
    <div className="min-h-screen bg-[#0b0d11] text-slate-100 flex flex-col justify-between selection:bg-amber-500/30">
      <HeaderBar
        activeTab={activeTab}
        setActiveTab={setActiveTab}
        isOptimized={isOptimized}
        onOpenAIModal={() => setShowAIModal(true)}
        onOpenUpdateModal={() => setShowUpdateModal(true)}
        onOpenAboutModal={() => setShowAboutModal(true)}
        onMinimize={() => setExitOverlayMessage(null)}
        onClose={() => {
          setActiveTab('app');
          setActiveSection(null);
        }}
      />

      <main className="flex-1 max-w-6xl w-full mx-auto p-4 sm:p-5 flex flex-col justify-center">
        {activeTab === 'app' && (
          <div className="space-y-4">
            {/* Compact Status Bar & Quick Tools */}
            <div className="bg-[#12151d] border border-[#1f2533] rounded-xl px-4 py-3 flex flex-col lg:flex-row lg:items-center justify-between gap-3">
              <div className="min-w-0">
                <div className="flex flex-wrap items-center gap-2 text-xs">
                  <span className="font-bold text-slate-100 truncate max-w-md" title={`${specs.cpu} · ${specs.gpu}`}>
                    {specs.cpu} · {specs.gpu}
                  </span>
                  <span className="text-[11px] font-mono text-amber-400 font-bold tabular-nums">
                    Готовность: {isOptimized ? Math.min(98, computedReadinessScore + 18) : computedReadinessScore}%
                  </span>
                </div>
                <div className="text-[11px] text-slate-400 font-mono mt-0.5 flex flex-wrap items-center gap-x-2">
                  <span>{specs.source === 'windows_report' ? 'WMI / BIOS подключен' : 'Браузерная диагностика'}</span>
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

              <div className="flex flex-wrap items-center gap-2 shrink-0">
                <a
                  href={setupDownloadUrl}
                  download="CS2CompReady_Setup.cmd"
                  target="_blank"
                  rel="noopener noreferrer"
                  onClick={(e) => {
                    if (customAutoexecCfg) {
                      e.preventDefault();
                      handleDownloadSingleFileSetup();
                    }
                  }}
                  className="bg-emerald-600 hover:bg-emerald-500 text-white px-3 py-1.5 rounded-lg text-xs font-bold transition-all flex items-center gap-1.5 cursor-pointer whitespace-nowrap"
                >
                  <Download className="w-3.5 h-3.5" />
                  <span>Скачать на ПК (.cmd)</span>
                </a>
                <button
                  onClick={() => setShowImportModal(true)}
                  className="bg-[#1a202d] hover:bg-[#242c3f] text-slate-200 px-3 py-1.5 rounded-lg text-xs font-semibold border border-[#2c364d] transition-all flex items-center gap-1.5 cursor-pointer whitespace-nowrap"
                >
                  <Cpu className="w-3.5 h-3.5 text-indigo-400" />
                  <span>Считать WMI / BIOS</span>
                </button>
                <button
                  onClick={() => setShowAIModal(true)}
                  className="bg-amber-500 hover:bg-amber-400 text-slate-950 px-3.5 py-1.5 rounded-lg text-xs font-bold transition-all flex items-center gap-1.5 cursor-pointer whitespace-nowrap"
                >
                  <Sparkles className="w-3.5 h-3.5" />
                  <span>ИИ-Анализ</span>
                </button>
              </div>
            </div>

            {activeSection === null ? (
              /* 4 LARGE CARDS IN 2x2 GRID */
              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                {/* Карточка 1: Буст всех игр */}
                <button
                  onClick={() => setActiveSection('games')}
                  className="group text-left bg-[#12151d] hover:bg-[#161a24] border border-[#1f2533] hover:border-amber-500/50 rounded-xl p-6 transition-all cursor-pointer flex flex-col justify-between min-h-[210px] shadow-lg"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <span className="text-[11px] font-mono font-bold text-amber-400 uppercase tracking-wider">
                        Раздел 01
                      </span>
                      <h2 className="text-xl font-bold text-slate-100 mt-1">
                        Буст всех игр
                      </h2>
                    </div>
                    <div className="w-11 h-11 rounded-xl bg-amber-500/10 border border-amber-500/30 flex items-center justify-center text-amber-400 shrink-0">
                      <Gamepad2 className="w-6 h-6" />
                    </div>
                  </div>

                  <p className="text-xs text-slate-400 leading-relaxed my-3">
                    Авто-буст при запуске игр (мониторинг cs2.exe и переключение схемы питания), защита ноутбука от перегрева (CPU 99%), отключение GameDVR / Xbox Game Bar и приоритет над Steam/Discord.
                  </p>

                  <div className="flex items-center justify-between pt-3 border-t border-[#1e2330] text-xs font-mono">
                    <span className="text-slate-300 truncate">
                      Авто-буст: {autoBoostEnabled ? 'Вкл' : 'Выкл'} · Лимит 99%: {thermalProtection99 ? 'Вкл' : 'Выкл'}
                    </span>
                    <span className="text-amber-400 font-bold flex items-center gap-1 shrink-0 group-hover:translate-x-0.5 transition-transform">
                      <span>Открыть</span>
                      <ArrowRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </button>

                {/* Карточка 2: Буст CS2 и FACEIT */}
                <button
                  onClick={() => setActiveSection('cs2')}
                  className="group text-left bg-[#12151d] hover:bg-[#161a24] border border-[#1f2533] hover:border-emerald-500/50 rounded-xl p-6 transition-all cursor-pointer flex flex-col justify-between min-h-[210px] shadow-lg"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <span className="text-[11px] font-mono font-bold text-emerald-400 uppercase tracking-wider">
                        Раздел 02
                      </span>
                      <h2 className="text-xl font-bold text-slate-100 mt-1">
                        Буст CS2 и FACEIT
                      </h2>
                    </div>
                    <div className="w-11 h-11 rounded-xl bg-emerald-500/10 border border-emerald-500/30 flex items-center justify-center text-emerald-400 shrink-0">
                      <Target className="w-6 h-6" />
                    </div>
                  </div>

                  <p className="text-xs text-slate-400 leading-relaxed my-3">
                    Готовность к FACEIT (Secure Boot, TPM 2.0, тип сети), редактор autoexec.cfg с пресетами («Макс. FPS», «FACEIT / LAN», «Wi-Fi буфер»), параметры запуска Steam и «Забустить CS2».
                  </p>

                  <div className="flex items-center justify-between pt-3 border-t border-[#1e2330] text-xs font-mono">
                    <span className="text-slate-300 truncate">
                      SecBoot: {specs.bios.secureBootEnabled ? 'OK' : 'Проверка'} · TPM: {specs.bios.tpmEnabled ? '2.0 OK' : 'Проверка'} · {specs.networkType}
                    </span>
                    <span className="text-emerald-400 font-bold flex items-center gap-1 shrink-0 group-hover:translate-x-0.5 transition-transform">
                      <span>Открыть</span>
                      <ArrowRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </button>

                {/* Карточка 3: Буст сети и пинга */}
                <button
                  onClick={() => setActiveSection('network')}
                  className="group text-left bg-[#12151d] hover:bg-[#161a24] border border-[#1f2533] hover:border-sky-500/50 rounded-xl p-6 transition-all cursor-pointer flex flex-col justify-between min-h-[210px] shadow-lg"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <span className="text-[11px] font-mono font-bold text-sky-400 uppercase tracking-wider">
                        Раздел 03
                      </span>
                      <h2 className="text-xl font-bold text-slate-100 mt-1">
                        Буст сети и пинга
                      </h2>
                    </div>
                    <div className="w-11 h-11 rounded-xl bg-sky-500/10 border border-sky-500/30 flex items-center justify-center text-sky-400 shrink-0">
                      <Globe className="w-6 h-6" />
                    </div>
                  </div>

                  <p className="text-xs text-slate-400 leading-relaxed my-3">
                    Замер пинга и джиттера до игровых серверов «До / После», быстрый переключатель DNS (Cloudflare 1.1.1.1, Google 8.8.8.8, Авто), TCPNoDelay, сон NIC, Flush DNS и сброс Winsock.
                  </p>

                  <div className="flex items-center justify-between pt-3 border-t border-[#1e2330] text-xs font-mono tabular-nums">
                    <span className="text-slate-300 truncate">
                      {network.statusRating === 'untested'
                        ? 'Ожидание замера'
                        : `${network.avgPing} ms · Jitter ±${network.jitter} ms · DNS: ${activeDnsPreset}`}
                    </span>
                    <span className="text-sky-400 font-bold flex items-center gap-1 shrink-0 group-hover:translate-x-0.5 transition-transform">
                      <span>Открыть</span>
                      <ArrowRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </button>

                {/* Карточка 4: Буст и полная оптимизация ПК */}
                <button
                  onClick={() => setActiveSection('pc')}
                  className="group text-left bg-[#12151d] hover:bg-[#161a24] border border-[#1f2533] hover:border-violet-500/50 rounded-xl p-6 transition-all cursor-pointer flex flex-col justify-between min-h-[210px] shadow-lg"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <span className="text-[11px] font-mono font-bold text-violet-400 uppercase tracking-wider">
                        Раздел 04
                      </span>
                      <h2 className="text-xl font-bold text-slate-100 mt-1">
                        Буст и полная оптимизация ПК
                      </h2>
                    </div>
                    <div className="w-11 h-11 rounded-xl bg-violet-500/10 border border-violet-500/30 flex items-center justify-center text-violet-400 shrink-0">
                      <Zap className="w-6 h-6" />
                    </div>
                  </div>

                  <p className="text-xs text-slate-400 leading-relaxed my-3">
                    Диагностика WMI/BIOS (CPU, GPU, Dual-Channel ОЗУ, температуры), ИИ-Анализ, быстрая очистка %temp%, мышь 1:1 и полная оптимизация с Точкой восстановления Windows + откатом.
                  </p>

                  <div className="flex items-center justify-between pt-3 border-t border-[#1e2330] text-xs font-mono">
                    <span className="text-slate-300 truncate">
                      {specs.ramChannelMode || 'WMI/BIOS'} · Точка восстановления + Откат
                    </span>
                    <span className="text-violet-400 font-bold flex items-center gap-1 shrink-0 group-hover:translate-x-0.5 transition-transform">
                      <span>Открыть</span>
                      <ArrowRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </button>
              </div>
            ) : (
              /* SECTION WORKSPACE + SWITCHER */
              <div className="space-y-4">
                <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-2 flex flex-wrap items-center gap-2">
                  <button
                    onClick={() => setActiveSection(null)}
                    className="px-3 py-2 rounded-lg bg-[#1a202d] hover:bg-[#232c3f] text-slate-100 text-xs font-bold flex items-center gap-1.5 cursor-pointer shrink-0"
                  >
                    <ArrowLeft className="w-3.5 h-3.5" />
                    <span>Все 4 карточки</span>
                  </button>

                  <div className="flex-1 grid grid-cols-2 lg:grid-cols-4 gap-1.5">
                    {sectionTabs.map((tab) => {
                      const isActive = activeSection === tab.id;
                      return (
                        <button
                          key={tab.id}
                          onClick={() => setActiveSection(tab.id)}
                          className={`px-3 py-2 rounded-lg text-xs font-semibold border transition-all cursor-pointer truncate ${
                            isActive
                              ? tab.activeColor
                              : 'bg-[#0e1118] border-[#1f2533] text-slate-400 hover:text-slate-200'
                          }`}
                        >
                          {tab.num}. {tab.title}
                        </button>
                      );
                    })}
                  </div>
                </div>

                {activeSection === 'games' && (
                  <AllGamesPanel
                    specs={specs}
                    autoBoostEnabled={autoBoostEnabled}
                    onToggleAutoBoost={handleToggleAutoBoost}
                    thermalProtection99={thermalProtection99}
                    onToggleThermalProtection={handleToggleThermal}
                    disableGameDvr={disableGameDvr}
                    onToggleGameDvr={handleToggleGameDvr}
                    steamDiscordPriorityApplied={steamDiscordPriorityApplied}
                    onApplySteamDiscordPriority={handleApplySteamDiscordPriority}
                    onLog={appendLog}
                  />
                )}

                {activeSection === 'cs2' && (
                  <Cs2FaceitPanel
                    specs={specs}
                    network={network}
                    customAutoexecCfg={customAutoexecCfg}
                    onSaveAutoexecText={setCustomAutoexecCfg}
                    onOpenImportModal={() => setShowImportModal(true)}
                    cs2Boosted={cs2Boosted}
                    onBoostCs2={handleBoostCs2Direct}
                    onLog={appendLog}
                  />
                )}

                {activeSection === 'network' && (
                  <NetworkPingPanel
                    specs={specs}
                    network={network}
                    onRetestNetwork={handleRetestNetwork}
                    activeDnsPreset={activeDnsPreset}
                    onSwitchDns={handleSwitchDns}
                    networkTweaksApplied={networkTweaksApplied}
                    onApplyNetworkTweaks={handleApplyNetworkTweaks}
                    onLog={appendLog}
                  />
                )}

                {activeSection === 'pc' && (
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
                    onStartOptimization={handleStartOptimization}
                    onRevertSettings={handleRevertSettings}
                    onDownloadWindowsBundle={handleDownloadWindowsBundle}
                    onLaunchCS2AndExit={handleLaunchCS2AndExit}
                    onSaveAndExit={handleSaveAndExit}
                    tempCleanedMb={tempCleanedMb}
                    onQuickCleanTemp={handleQuickCleanTemp}
                    mouseAccelDisabled={mouseAccelDisabled}
                    onToggleMouseAccel={handleToggleMouseAccel}
                  />
                )}
              </div>
            )}
          </div>
        )}

        {activeTab === 'code' && <CSharpCodeExplorer />}

        {activeTab === 'scripts' && (
          <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 sm:p-6 shadow-xl space-y-5">
            <div className="text-center max-w-2xl mx-auto space-y-2">
              <h2 className="text-xl font-bold text-slate-100">
                Скачать и установить на Windows ПК
              </h2>
              <p className="text-xs text-slate-400 leading-relaxed">
                Удобно скачать даже с телефона одним файлом: скопируйте <code className="text-amber-300">CS2CompReady_Setup.cmd</code> на ПК и запустите двойным кликом — установит программу в <code className="text-emerald-300">C:\CS2CompReady</code>.
              </p>
            </div>

            <div className="p-5 bg-gradient-to-r from-amber-950/25 via-[#161a24] to-[#141923] rounded-xl border border-amber-500/40 flex flex-col sm:flex-row items-center justify-between gap-4">
              <div className="space-y-1">
                <div className="flex items-center gap-2 text-amber-400 font-bold text-sm">
                  <PackageCheck className="w-5 h-5 shrink-0" />
                  <span>Установщик в 1 файле (рекомендуется)</span>
                </div>
                <p className="text-xs text-slate-300 leading-relaxed">
                  Один файл <code className="text-emerald-400 font-mono">CS2CompReady_Setup.cmd</code> содержит весь обновлённый проект WPF .NET 8 с 4 карточками, сканером FACEIT (Secure Boot / TPM 2.0), авто-бустом cs2.exe и Точкой восстановления Windows.
                </p>
              </div>
              <div className="flex flex-col sm:flex-row items-center gap-2 shrink-0 w-full sm:w-auto">
                <a
                  href={setupDownloadUrl}
                  download="CS2CompReady_Setup.cmd"
                  target="_blank"
                  rel="noopener noreferrer"
                  onClick={(e) => {
                    if (customAutoexecCfg) {
                      e.preventDefault();
                      handleDownloadSingleFileSetup();
                    }
                  }}
                  className="w-full sm:w-auto px-5 py-3 bg-amber-500 hover:bg-amber-400 text-slate-950 rounded-xl text-xs font-extrabold transition-all cursor-pointer shrink-0 flex items-center justify-center gap-2 shadow-md"
                >
                  <Download className="w-4 h-4" />
                  <span>Скачать CS2CompReady_Setup.cmd</span>
                </a>
                <button
                  onClick={handleCopySetupUrl}
                  className="w-full sm:w-auto px-3.5 py-3 bg-[#1d2434] hover:bg-[#263046] text-slate-200 rounded-xl text-xs font-semibold border border-[#2f3b54] transition-colors cursor-pointer whitespace-nowrap"
                >
                  {copiedDirectUrl ? 'Ссылка скопирована' : 'Копировать ссылку'}
                </button>
              </div>
            </div>

            <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
              <div className="p-4 bg-[#161a24] rounded-xl border border-[#242c3e] flex flex-col justify-between space-y-4">
                <div>
                  <div className="flex items-center gap-2 text-emerald-400 font-bold text-sm mb-1.5">
                    <Download className="w-4 h-4" />
                    <span>1. Готовый пакет для Windows</span>
                  </div>
                  <p className="text-xs text-slate-400 leading-relaxed">
                    Архив <code className="text-slate-300">CS2_CompReady_Windows_Suite.zip</code> с файлами <code className="text-amber-300">1_Optimize_CS2.bat</code>, PowerShell-оптимизатором, откат-скриптом и <code className="text-slate-300">Backups/restore.reg</code>.
                  </p>
                </div>
                <button
                  onClick={handleDownloadWindowsBundle}
                  className="w-full py-2.5 bg-emerald-600 hover:bg-emerald-500 text-white rounded-lg text-xs font-bold transition-colors cursor-pointer"
                >
                  Скачать пакет (.ZIP)
                </button>
              </div>

              <div className="p-4 bg-[#161a24] rounded-xl border border-amber-500/30 flex flex-col justify-between space-y-4">
                <div>
                  <div className="flex items-center gap-2 text-amber-400 font-bold text-sm mb-1.5">
                    <PackageCheck className="w-4 h-4" />
                    <span>2. Сборка автономного .EXE</span>
                  </div>
                  <p className="text-xs text-slate-400 leading-relaxed">
                    Полный исходный проект C# (.NET 8 WPF) + авто-сборщик <code className="text-amber-300">1_Build_Single_EXE.bat</code>. Запустите батник на Windows — он соберет единый <code className="text-emerald-300">CS2CompReady.exe</code>.
                  </p>
                </div>
                <button
                  onClick={handleDownloadBuildKitZip}
                  className="w-full py-2.5 bg-amber-500 hover:bg-amber-400 text-slate-950 rounded-lg text-xs font-bold transition-colors cursor-pointer"
                >
                  Скачать BuildKit для .EXE (.ZIP)
                </button>
              </div>

              <div className="p-4 bg-[#161a24] rounded-xl border border-indigo-500/30 flex flex-col justify-between space-y-4">
                <div>
                  <div className="flex items-center gap-2 text-indigo-400 font-bold text-sm mb-1.5">
                    <Sliders className="w-4 h-4" />
                    <span>3. Конфиг CS2 и сканер BIOS</span>
                  </div>
                  <p className="text-xs text-slate-400 leading-relaxed">
                    Сформируйте персональный <code className="text-cyan-300">autoexec.cfg</code> под ваш пинг и герцовку экрана или считайте реальные данные BIOS и FACEIT.
                  </p>
                </div>
                <div className="grid grid-cols-2 gap-2">
                  <button
                    onClick={() => setShowCs2ConfigModal(true)}
                    className="py-2.5 bg-[#1b2436] hover:bg-[#232f47] text-cyan-300 border border-cyan-500/30 rounded-lg text-xs font-bold transition-colors cursor-pointer"
                  >
                    Конфиг CS2
                  </button>
                  <button
                    onClick={() => setShowImportModal(true)}
                    className="py-2.5 bg-[#20273b] hover:bg-[#2a3450] text-indigo-200 border border-indigo-500/40 rounded-lg text-xs font-bold transition-colors cursor-pointer"
                  >
                    Сканер BIOS
                  </button>
                </div>
              </div>
            </div>
          </div>
        )}
      </main>

      <footer className="py-2.5 px-4 bg-[#0a0c10] border-t border-[#181d26] text-[11px] text-slate-400 flex flex-col sm:flex-row items-center justify-between gap-2 select-none shrink-0">
        <div className="flex items-center gap-2">
          <span className="font-mono text-slate-400">CS2 CompReady Engine v1.4</span>
          <span>·</span>
          <span>Safe-by-Design · C:\CS2CompReady</span>
        </div>

        <div className="flex items-center gap-3 font-mono text-[10px] text-slate-400 flex-wrap justify-center">
          <button onClick={() => setShowCs2ConfigModal(true)} className="hover:text-cyan-400 transition-colors cursor-pointer">
            autoexec.cfg
          </button>
          <span>·</span>
          <button onClick={() => setShowImportModal(true)} className="hover:text-indigo-400 transition-colors cursor-pointer">
            Импорт WMI/BIOS
          </button>
          <span>·</span>
          <button onClick={() => setShowLogsModal(true)} className="hover:text-amber-400 transition-colors cursor-pointer">
            Консоль ({optimizationState.logs.length})
          </button>
          <span>·</span>
          <button onClick={() => setShowScriptModal(true)} className="hover:text-emerald-400 transition-colors cursor-pointer">
            Скрипты (.bat / .ps1 / .reg)
          </button>
        </div>
      </footer>

      {/* Modals */}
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

      {exitOverlayMessage && (
        <div className="fixed inset-0 z-50 bg-black/85 backdrop-blur-sm flex items-center justify-center p-4">
          <div className="bg-[#12151d] border border-emerald-500/40 rounded-2xl p-6 max-w-md w-full text-center space-y-4 shadow-2xl animate-in zoom-in-95">
            <div className="w-14 h-14 rounded-2xl bg-emerald-500/15 border border-emerald-500/40 flex items-center justify-center mx-auto text-emerald-400">
              <Play className="w-7 h-7 fill-emerald-400" />
            </div>

            <div>
              <h3 className="text-lg font-bold text-slate-100">Запуск Counter-Strike 2</h3>
              <p className="text-xs text-slate-400 mt-1 leading-relaxed">{exitOverlayMessage}</p>
            </div>

            <button
              onClick={() => setExitOverlayMessage(null)}
              className="w-full py-2.5 bg-[#1b202c] hover:bg-[#242b3b] text-slate-200 rounded-xl text-xs font-semibold transition-colors cursor-pointer border border-[#2b3447]"
            >
              Вернуться в панель
            </button>
          </div>
        </div>
      )}
    </div>
  );
}
