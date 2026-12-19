import React, { useState, useMemo, useRef } from 'react';
import { HardwareSpecs, NetworkHealth } from '../../types';
import {
  AutoexecPresetId,
  PRO_CROSSHAIR_PRESETS,
  ProCrosshairPreset,
  buildCs2AutoexecPreset,
  buildSteamCacheCleanPowerShell,
  buildSteamRepairAndRestartPowerShell,
  buildCs2FullRepairPowerShell,
  buildAntiLagGuardPowerShell,
  insertProCrosshairIntoAutoexec,
} from '../../data/optimizationScript';
import { buildCs2VideoTxt, classifyHardwareTier } from '../../data/boostlabData';
import { PresentMonAnalyzerCard } from '../PresentMonAnalyzerCard';
import {
  Gamepad2,
  Flame,
  ShieldCheck,
  ShieldAlert,
  Wifi,
  Network,
  Check,
  Copy,
  Download,
  Sliders,
  Upload,
  FolderOpen,
  Crosshair,
  FileJson,
  RotateCcw,
  Cpu,
  Trash2,
  Zap,
  MonitorOff,
  Headphones,
  Activity,
  Laptop,
  Monitor,
  Wrench,
  Stethoscope,
  Gauge,
} from 'lucide-react';

interface GameAndCs2PanelProps {
  specs: HardwareSpecs;
  network: NetworkHealth;
  autoBoostEnabled: boolean;
  onToggleAutoBoost: (enabled: boolean) => void;
  antiLagGuardEnabled: boolean;
  onToggleAntiLagGuard: (enabled: boolean) => void;
  thermalProtection99: boolean;
  onToggleThermalProtection: (enabled: boolean) => void;
  disableGameDvr: boolean;
  onToggleGameDvr: (disabled: boolean) => void;
  steamDiscordPriorityApplied: boolean;
  onApplySteamDiscordPriority: () => void;
  customAutoexecCfg?: string;
  onSaveAutoexecText: (cfgText: string) => void;
  onOpenImportModal: () => void;
  cs2Boosted: boolean;
  onBoostCs2: () => void;
  onLog: (msg: string) => void;
}

const BACKUP_AUTOEXEC_KEY = 'cs2_compready_autoexec_backup_v1';
const BACKUP_VIDEO_KEY = 'cs2_compready_video_backup_v1';

export const GameAndCs2Panel: React.FC<GameAndCs2PanelProps> = ({
  specs,
  network,
  autoBoostEnabled,
  onToggleAutoBoost,
  antiLagGuardEnabled,
  onToggleAntiLagGuard,
  thermalProtection99,
  onToggleThermalProtection,
  disableGameDvr,
  onToggleGameDvr,
  steamDiscordPriorityApplied,
  onApplySteamDiscordPriority,
  customAutoexecCfg,
  onSaveAutoexecText,
  onOpenImportModal,
  cs2Boosted,
  onBoostCs2,
  onLog,
}) => {
  const [copiedKey, setCopiedKey] = useState<string | null>(null);

  const copyCommand = (key: string, cmd: string, label: string) => {
    navigator.clipboard.writeText(cmd);
    setCopiedKey(key);
    onLog(`[Команда] Скопирован PowerShell-код (${label}) для выполнения на ПК.`);
    setTimeout(() => setCopiedKey(null), 1800);
  };

  const watcherScript =
    `$prev = (powercfg /getactivescheme) -replace '.*: ([0-9a-f-]+).*','$1'; while($true){ if(Get-Process cs2 -ErrorAction SilentlyContinue){ powercfg -setactive e9a42b02-d5df-448d-aa00-03f14749eb61 } else { powercfg -setactive $prev }; Start-Sleep -Seconds 3 }`;

  const ramFreeBefore = specs.ramFreeGb != null ? `${specs.ramFreeGb} GB` : '—';
  const ramEstimatedAfter =
    specs.ramFreeGb != null
      ? `${(specs.ramFreeGb + (autoBoostEnabled ? 1.4 : 0)).toFixed(1)} GB`
      : autoBoostEnabled
        ? 'Standby очищен'
        : '—';

  // CS2 Config State
  const defaultPreset: AutoexecPresetId =
    specs.networkType === 'Wi-Fi' ? 'wifi_buffer' : 'faceit_lan';

  const hardwareTier = useMemo(() => classifyHardwareTier(specs), [specs]);
  const generatedVideo = useMemo(() => buildCs2VideoTxt(specs), [specs]);

  const [selectedPreset, setSelectedPreset] = useState<AutoexecPresetId>(defaultPreset);
  const [selectedProCrosshair, setSelectedProCrosshair] = useState<string>('');
  const [editorTab, setEditorTab] = useState<'autoexec' | 'video'>('autoexec');
  const [cfgPath, setCfgPath] = useState<string>(
    'C:\\Program Files (x86)\\Steam\\steamapps\\common\\Counter-Strike Global Offensive\\game\\csgo\\cfg\\autoexec.cfg'
  );
  const [editorText, setEditorText] = useState<string>(() => {
    if (customAutoexecCfg) return customAutoexecCfg;
    return buildCs2AutoexecPreset(defaultPreset, {
      cpuCores: specs.cpuCores,
      measuredHz: specs.refreshRateHz,
    }).cfgContent;
  });
  const [videoText, setVideoText] = useState<string>(() => generatedVideo.content);

  // Safe Steam Launch Options (STRICTLY NO -high and NO -threads)
  const [optConsole, setOptConsole] = useState(true);
  const [optNojoy, setOptNojoy] = useState(true);
  const [optExecAutoexec, setOptExecAutoexec] = useState(true);
  const [optUncapFps, setOptUncapFps] = useState(false);
  const [launchFpsMax, setLaunchFpsMax] = useState<number>(0);

  const [savedSuccess, setSavedSuccess] = useState(false);
  const [copiedLaunch, setCopiedLaunch] = useState(false);
  const [copiedSteamCleanPs, setCopiedSteamCleanPs] = useState(false);
  const [copiedSteamRepairPs, setCopiedSteamRepairPs] = useState(false);
  const [copiedCs2RepairPs, setCopiedCs2RepairPs] = useState(false);
  const [steamCacheBusy, setSteamCacheBusy] = useState(false);
  const [steamCacheStatus, setSteamCacheStatus] = useState<string | null>(null);
  const [autoBoostStatus, setAutoBoostStatus] = useState<string | null>(null);
  const [hasBackup, setHasBackup] = useState<boolean>(() => {
    try {
      return Boolean(localStorage.getItem(BACKUP_AUTOEXEC_KEY));
    } catch {
      return false;
    }
  });
  const importFileRef = useRef<HTMLInputElement | null>(null);

  const handleSelectPreset = (preset: AutoexecPresetId) => {
    setSelectedPreset(preset);
    const isWifi = specs.networkType === 'Wi-Fi' || (network.jitter ?? 0) > 3.0 || (network.packetLossPercent ?? 0) > 0;
    let next = buildCs2AutoexecPreset(preset, {
      cpuCores: specs.cpuCores,
      measuredHz: specs.refreshRateHz,
      isWifi,
      isLaptop: specs.isLaptop,
    }).cfgContent;
    if (selectedProCrosshair) {
      next = insertProCrosshairIntoAutoexec(next, selectedProCrosshair as ProCrosshairPreset['key']);
    }
    setEditorText(next);
    if (preset === 'max_fps') {
      const maxVideo = buildCs2VideoTxt(specs, undefined, undefined, undefined, 'max_fps');
      setVideoText(maxVideo.content);
      setOptUncapFps(true);
      setLaunchFpsMax(0);
      setAutoBoostStatus(
        'Режим «Макс. FPS»: ограничение fps_max 0 снято, видео 1280×960 (MSAA/AO Выкл, Reflex Вкл). В реальных матчах Source 2 итоговый FPS зависит от железа и карты.'
      );
    } else if (preset === 'low_end_pc') {
      const lowVideo = buildCs2VideoTxt(specs, undefined, undefined, undefined, 'low_end_pc');
      setVideoText(lowVideo.content);
      setOptUncapFps(false);
      setLaunchFpsMax(120);
      setAutoBoostStatus(
        'Режим «Слабый ПК (i5 5-го поколения)»: видео 1024×768, текстуры 512, лимит 120 FPS (45 в меню), увеличенный буфер звука без треска.'
      );
    } else if (preset === 'best_for_pc') {
      const balVideo = buildCs2VideoTxt(specs);
      setVideoText(balVideo.content);
      setOptUncapFps(false);
      setLaunchFpsMax(0);
    }
    const label =
      preset === 'best_for_pc'
        ? `Лучший конфиг под действующий ПК (${specs.cpu} | ${specs.gpu} | ${specs.refreshRateHz || 144}Hz)`
        : preset === 'max_fps'
          ? 'Макс. FPS (без лимита / i9 KF)'
          : preset === 'low_end_pc'
            ? 'Слабый ПК (i5 5-го поколения)'
            : preset === 'faceit_lan'
              ? 'FACEIT / LAN'
              : 'Wi-Fi с буфером тиков';
    onLog(`[autoexec.cfg] Загружен пресет «${label}».`);
  };

  const handleInsertProCrosshair = (key: ProCrosshairPreset['key']) => {
    const preset = PRO_CROSSHAIR_PRESETS.find((p) => p.key === key);
    const updated = insertProCrosshairIntoAutoexec(editorText, key);
    setSelectedProCrosshair(key);
    setEditorText(updated);
    onSaveAutoexecText(updated);
    onLog(
      `[Про-конфиг] В autoexec.cfg загружен полный конфиг ${preset?.playerName} (${preset?.dpiSensNote}; прицел, sens, viewmodel, радар, звук).`
    );
  };

  const handleApplyProVideo = () => {
    const preset =
      PRO_CROSSHAIR_PRESETS.find((p) => p.key === selectedProCrosshair) || PRO_CROSSHAIR_PRESETS[0];
    const generated = buildCs2VideoTxt(
      specs,
      preset.videoWidth,
      preset.videoHeight,
      `${preset.playerName} ${preset.resolutionNote}`
    );
    setVideoText(generated.content);
    setEditorTab('video');
    onLog(
      `[cs2_video.txt] Сформированы видео-настройки ${preset.playerName}: ${preset.resolutionNote}, Reflex On, MSAA 2x, AO Off.`
    );
  };

  const launchString = useMemo(() => {
    const parts: string[] = [];
    if (optConsole) parts.push('-console');
    if (optNojoy) parts.push('-nojoy');
    if (optExecAutoexec) parts.push('+exec autoexec.cfg');
    if (optUncapFps) parts.push('+fps_max 0');
    else if (launchFpsMax > 0) parts.push(`+fps_max ${launchFpsMax}`);
    return parts.join(' ');
  }, [optConsole, optNojoy, optExecAutoexec, optUncapFps, launchFpsMax]);

  const handleSaveToFolder = () => {
    onSaveAutoexecText(editorText);
    const activeFile = editorTab === 'autoexec' ? 'autoexec.cfg' : 'cs2_video.txt';
    const content = editorTab === 'autoexec' ? editorText : videoText;
    const blob = new Blob([content], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = activeFile;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);

    setSavedSuccess(true);
    onLog(`[CS2 Config] Файл ${activeFile} сохранён и добавлен в профиль установщика.`);
    setTimeout(() => setSavedSuccess(false), 2500);
  };

  const handleSmartAutoBoostAndLaunch = () => {
    onBoostCs2();
    setAutoBoostStatus('Высокая производительность GPU для cs2.exe активна. Запуск CS2...');
    onLog('[АВТО-БУСТ CS2] Применены параметры High-Perf GPU. Запуск Counter-Strike 2 (steam://rungameid/730)...');
    try {
      window.location.href = 'steam://rungameid/730';
    } catch {
      // handled
    }
  };

  const handleLaunchLowEndPc = () => {
    handleSelectPreset('low_end_pc');
    setAutoBoostStatus(
      'Подготовлен облегчённый режим для слабого ПК (i5 5-го пок.): 1024×768, текстуры 512, fps_max 120, snd_mixahead 0.05. Запуск CS2...'
    );
    onLog('[Слабый ПК i5 5-го пок.] Загружен лёгкий конфиг (1024×768, fps_max 120) и выполнен запуск CS2...');
    try {
      window.location.href = 'steam://rungameid/730';
    } catch {
      // handled
    }
  };

  const handleCleanSteamCache = async () => {
    if (steamCacheBusy) return;
    setSteamCacheBusy(true);
    try {
      navigator.clipboard.writeText(buildSteamCacheCleanPowerShell());
    } catch {
      // clipboard unavailable
    }
    await new Promise((r) => setTimeout(r, 250));
    setSteamCacheBusy(false);
    setSteamCacheStatus(
      'Команда безопасной очистки кэша Steam (-shutdown + htmlcache/httpcache/logs/dumps, без удаления shadercache и userdata) скопирована в буфер! Вставьте в PowerShell на ПК (Win+X → Терминал).'
    );
    onLog('[Steam Cache] Скопирована PowerShell-команда безопасной очистки веб-кэша Steam (shadercache и userdata сохраняются).');
  };

  const handleCopySteamCleanPs = () => {
    navigator.clipboard.writeText(buildSteamCacheCleanPowerShell());
    setCopiedSteamCleanPs(true);
    onLog('[Steam Cache] Скопирована PowerShell-команда безопасной очистки кэша Steam.');
    setTimeout(() => setCopiedSteamCleanPs(false), 2000);
  };

  const handleRepairSteamScript = () => {
    navigator.clipboard.writeText(buildSteamRepairAndRestartPowerShell());
    setCopiedSteamRepairPs(true);
    setSteamCacheStatus(
      'Команда сброса зависшего Steam (kill zombie + очистка htmlcache/IFEO + DNS Авто + -no-cef-sandbox) скопирована. Вставьте в PowerShell на ПК (Win+X → Терминал).'
    );
    onLog('[Steam Rescue] Скопирован PowerShell-скрипт снятия зависшего Steam из диспетчера задач и перезапуска без песочницы CEF.');
    setTimeout(() => setCopiedSteamRepairPs(false), 2500);
  };

  const handleCopyCs2RepairScript = () => {
    navigator.clipboard.writeText(buildCs2FullRepairPowerShell());
    setCopiedCs2RepairPs(true);
    setSteamCacheStatus(
      'Скрипт полного ремонта CS2 (откат твиков Windows/GPU/сети + очистка IFEO/AppCompat + сброс DNS + проверка файлов steam://validate/730) скопирован. Вставьте в PowerShell (Win+X → Терминал (администратор)) и один раз перезагрузите ПК.'
    );
    onLog('[CS2 Repair] Скопирован PowerShell-скрипт полного отката рискованных твиков и проверки файлов CS2.');
    setTimeout(() => setCopiedCs2RepairPs(false), 2800);
  };

  const handleRestoreConfigBackup = () => {
    try {
      const prevAutoexec = localStorage.getItem(BACKUP_AUTOEXEC_KEY);
      const prevVideo = localStorage.getItem(BACKUP_VIDEO_KEY);
      if (prevAutoexec) {
        setEditorText(prevAutoexec);
        onSaveAutoexecText(prevAutoexec);
      }
      if (prevVideo) setVideoText(prevVideo);
      setAutoBoostStatus('Прежний конфиг восстановлен из резервной копии.');
      onLog('[Бэкап CS2] Конфигурация восстановлена из резервной копии.');
    } catch {
      onLog('[Бэкап CS2] Не удалось прочитать локальный бэкап.');
    }
  };

  const handleCopyLaunch = () => {
    navigator.clipboard.writeText(launchString);
    setCopiedLaunch(true);
    onLog(`[Steam] Скопированы безопасные параметры запуска CS2: ${launchString}`);
    setTimeout(() => setCopiedLaunch(false), 2000);
  };

  const handleExportProfileJson = () => {
    const payload = {
      engineVersion: '1.5.0',
      exportedAt: new Date().toLocaleString('ru-RU'),
      hardwareTier,
      autoexecPreset: selectedPreset,
      proCrosshairKey: selectedProCrosshair,
      steamLaunchOptions: launchString,
      cfgPath,
      autoexecContent: editorText,
      cs2VideoContent: videoText,
    };
    const blob = new Blob([JSON.stringify(payload, null, 2)], { type: 'application/json;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'cs2_compready_profile.json';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
    onLog('[Профиль] Конфиг и параметры запуска CS2 экспортированы.');
  };

  const handleImportProfileJson = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      try {
        const parsed = JSON.parse(String(reader.result || '{}'));
        if (typeof parsed.autoexecContent === 'string' && parsed.autoexecContent.trim()) {
          setEditorText(parsed.autoexecContent);
          onSaveAutoexecText(parsed.autoexecContent);
        }
        if (typeof parsed.cs2VideoContent === 'string' && parsed.cs2VideoContent.trim()) {
          setVideoText(parsed.cs2VideoContent);
        }
        onLog(`[Профиль] Успешно импортирован профиль ${file.name}.`);
      } catch {
        onLog('[Профиль] Ошибка чтения JSON-файла.');
      }
    };
    reader.readAsText(file);
    e.target.value = '';
  };

  const sbOk = specs.bios.secureBootEnabled === true;
  const sbUnknown = specs.bios.secureBootEnabled === null || specs.bios.secureBootEnabled === undefined;
  const tpmOk = specs.bios.tpmEnabled === true;
  const tpmUnknown = specs.bios.tpmEnabled === null || specs.bios.tpmEnabled === undefined;
  const netCableOk = specs.networkType === 'Ethernet';

  return (
    <div className="space-y-6">
      {/* HEADER HERO BANNER */}
      <div className="glass-panel rounded-2xl p-5 border border-blue-500/30 flex flex-col md:flex-row md:items-center justify-between gap-4 bg-gradient-to-r from-blue-950/20 via-[#13161F] to-emerald-950/25">
        <div className="space-y-1">
          <div className="flex items-center gap-2">
            <div className="p-2 rounded-xl bg-blue-500/20 text-blue-400 border border-blue-500/30">
              <Gamepad2 className="w-6 h-6" />
            </div>
            <div>
              <h2 className="text-lg font-bold text-slate-100">Единое игровое меню: Игры и CS2 CompReady</h2>
              <p className="text-xs text-slate-400">
                Полный комплекс оптимизации для Counter-Strike 2, FACEIT и всех игр ПК в одном месте.
              </p>
            </div>
          </div>
        </div>

        <div className="flex items-center gap-2">
          <span className="text-xs font-mono px-3 py-1.5 rounded-xl bg-blue-500/10 text-blue-400 border border-blue-500/25 font-semibold">
            {specs.isLaptop ? '💻 Ноутбук' : '🖥️ Стационарный ПК'} · {specs.cpuCores} потоков
          </span>
        </div>
      </div>

      {/* PART 1: SMART AUTO-BOOST CS2 & LAUNCHER */}
      <div className="glass-panel rounded-2xl p-5 border border-rose-500/40 space-y-4">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-2">
          <div>
            <div className="flex items-center gap-2 flex-wrap">
              <span className="text-sm font-extrabold text-white flex items-center gap-2">
                <Flame className="w-4.5 h-4.5 text-rose-500" />
                <span>Умный Авто-Буст CS2 под ваше железо + Запуск</span>
              </span>
              <span className="text-[11px] font-mono px-2 py-0.5 rounded-md bg-blue-600/20 border border-blue-500/40 text-blue-300 font-bold">
                Класс ПК: {hardwareTier}
              </span>
            </div>
            <p className="text-xs text-slate-300 mt-1">
              Переводит видеокарту и питание в режим максимальной производительности и запускает CS2 без перезаписи ваших конфигов.
            </p>
          </div>
          <div className="text-[11px] font-mono text-slate-400 flex items-center gap-1.5 shrink-0">
            <Cpu className="w-3.5 h-3.5 text-blue-400" />
            <span className="truncate max-w-[230px]">{specs.gpu}</span>
          </div>
        </div>

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-3">
          <button
            onClick={handleSmartAutoBoostAndLaunch}
            data-htip="cs2_btn_autoboost"
            className="lg:col-span-7 py-3.5 px-5 rounded-xl bg-rose-600 hover:bg-rose-700 active:bg-rose-800 text-white font-extrabold text-sm tracking-wide flex items-center justify-center gap-2 transition-all cursor-pointer shadow-lg shadow-rose-600/30"
          >
            <Flame className="w-4.5 h-4.5" />
            <span>АВТО-БУСТ CS2 (ПОД МОЁ ЖЕЛЕЗО + ЗАПУСК)</span>
          </button>

          <div className="lg:col-span-5 flex items-center gap-2">
            <button
              onClick={handleCleanSteamCache}
              disabled={steamCacheBusy}
              data-htip="cs2_btn_clean_steam"
              className="flex-1 py-3.5 px-3 rounded-xl bg-blue-600/20 hover:bg-blue-600 text-blue-300 hover:text-white border border-blue-500/40 font-bold text-xs flex items-center justify-center gap-1.5 transition-all cursor-pointer disabled:opacity-60"
            >
              <Trash2 className="w-3.5 h-3.5" />
              <span>{steamCacheBusy ? 'Очистка...' : 'Кэш Steam'}</span>
            </button>

            <button
              onClick={handleRestoreConfigBackup}
              data-htip="cs2_btn_restore_backup"
              className="flex-1 py-3.5 px-3 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/15 font-bold text-xs flex items-center justify-center gap-1.5 transition-all cursor-pointer"
            >
              <RotateCcw className="w-3.5 h-3.5 text-blue-400" />
              <span>Бэкап конфига{hasBackup ? ' ✓' : ''}</span>
            </button>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2 pt-1">
          <button
            onClick={handleLaunchLowEndPc}
            data-htip="cs2_btn_launch_low_end"
            className="py-2.5 px-4 rounded-xl bg-violet-600/25 hover:bg-violet-600/40 text-violet-200 border border-violet-500/50 font-bold text-xs flex items-center gap-2 transition-all cursor-pointer"
          >
            <Gauge className="w-3.5 h-3.5 text-violet-300" />
            <span>Запуск для слабого ПК (i5 5-го пок.)</span>
          </button>
          <button
            onClick={handleCopyCs2RepairScript}
            data-htip="cs2_btn_repair_cs2"
            className="py-2.5 px-4 rounded-xl bg-emerald-500/15 hover:bg-emerald-500/25 text-emerald-300 border border-emerald-500/40 font-bold text-xs flex items-center gap-2 transition-all cursor-pointer"
          >
            {copiedCs2RepairPs ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Stethoscope className="w-3.5 h-3.5" />}
            <span>
              {copiedCs2RepairPs
                ? 'Скрипт ремонта CS2 скопирован — вставьте в PowerShell!'
                : 'Починить вылеты и долгий запуск CS2 (PS1)'}
            </span>
          </button>

          <button
            onClick={handleRepairSteamScript}
            data-htip="cs2_btn_repair_steam"
            className="py-2.5 px-4 rounded-xl bg-amber-500/15 hover:bg-amber-500/25 text-amber-300 border border-amber-500/40 font-bold text-xs flex items-center gap-2 transition-all cursor-pointer"
          >
            {copiedSteamRepairPs ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Wrench className="w-3.5 h-3.5" />}
            <span>
              {copiedSteamRepairPs
                ? 'Скрипт сброса Steam скопирован — вставьте в PowerShell!'
                : 'Завис Steam в диспетчере задач? Сбросить и запустить (PS1)'}
            </span>
          </button>

          <button
            onClick={handleCopySteamCleanPs}
            data-htip="cs2_btn_copy_repair_steam"
            className="py-2.5 px-3.5 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/10 font-mono text-[11px] flex items-center gap-1.5 transition-all cursor-pointer"
          >
            {copiedSteamCleanPs ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
            <span>{copiedSteamCleanPs ? 'PS1 кэша скопирован' : 'Копировать PS1 очистки кэша'}</span>
          </button>
        </div>

        {autoBoostStatus && (
          <div className="text-xs font-mono text-emerald-400 bg-emerald-950/30 border border-emerald-500/30 rounded-xl px-3.5 py-2">
            ✓ {autoBoostStatus}
          </div>
        )}
        {steamCacheStatus && (
          <div className="text-xs font-mono text-amber-300 bg-amber-950/30 border border-amber-500/30 rounded-xl px-3.5 py-2">
            ℹ {steamCacheStatus}
          </div>
        )}
      </div>

      {/* PART 2: ALL GAMES TOGGLES (Auto-Boost, Anti-Lag Guard, Thermal 99%, GameDVR) */}
      <div className="glass-panel rounded-2xl p-5 space-y-4">
        <div className="pb-3 border-b border-white/10">
          <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
            <Zap className="w-4.5 h-4.5 text-blue-500" />
            <span>Глобальный буст игр и фоновые службы Windows</span>
          </h3>
          <p className="text-xs text-slate-400 mt-0.5">
            Мониторинг запущенных игр, блокировка фоновых обновлений Windows Update и управление частотой процессора.
          </p>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
          {/* Toggle 1: Auto-Boost */}
          <div className="p-3.5 rounded-xl glass-subpanel flex items-center justify-between gap-3">
            <div className="space-y-0.5">
              <span className="text-xs font-bold text-slate-100 block">Авто-буст при старте игр (cs2.exe)</span>
              <span className="text-[11px] text-slate-400 block leading-tight">Максимальная производительность при входе в игру.</span>
            </div>
            <button
              type="button"
              role="switch"
              aria-checked={autoBoostEnabled}
              data-htip="games_switch_autoboost"
              onClick={() => onToggleAutoBoost(!autoBoostEnabled)}
              className={`relative inline-flex h-6 w-12 items-center rounded-full transition-colors cursor-pointer border shrink-0 ${
                autoBoostEnabled ? 'bg-blue-600 border-blue-400' : 'bg-slate-800 border-slate-700'
              }`}
            >
              <span className={`inline-block h-4 w-4 transform rounded-full bg-white transition-transform ${autoBoostEnabled ? 'translate-x-7' : 'translate-x-1'}`} />
            </button>
          </div>

          {/* Toggle 2: Anti-Lag Guard */}
          <div className="p-3.5 rounded-xl glass-subpanel flex items-center justify-between gap-3">
            <div className="space-y-0.5">
              <span className="text-xs font-bold text-slate-100 block">Anti-Lag Guard (пауза Windows Update)</span>
              <span className="text-[11px] text-slate-400 block leading-tight">Убирает внезапные фризы из-за фоновых загрузок.</span>
            </div>
            <button
              type="button"
              role="switch"
              aria-checked={antiLagGuardEnabled}
              data-htip="games_switch_antilag"
              onClick={() => onToggleAntiLagGuard(!antiLagGuardEnabled)}
              className={`relative inline-flex h-6 w-12 items-center rounded-full transition-colors cursor-pointer border shrink-0 ${
                antiLagGuardEnabled ? 'bg-blue-600 border-blue-400' : 'bg-slate-800 border-slate-700'
              }`}
            >
              <span className={`inline-block h-4 w-4 transform rounded-full bg-white transition-transform ${antiLagGuardEnabled ? 'translate-x-7' : 'translate-x-1'}`} />
            </button>
          </div>

          {/* Toggle 3: Thermal Protection */}
          <div className="p-3.5 rounded-xl glass-subpanel flex items-center justify-between gap-3">
            <div className="space-y-0.5">
              <span className="text-xs font-bold text-slate-100 block">
                {specs.isLaptop ? 'Защита от перегрева ноутбука (99%)' : 'Максимальный турбобуст (100%)'}
              </span>
              <span className="text-[11px] text-slate-400 block leading-tight">Стабильная частота кадров без температурного троттлинга.</span>
            </div>
            <button
              type="button"
              role="switch"
              aria-checked={thermalProtection99}
              data-htip="games_switch_thermal"
              onClick={() => onToggleThermalProtection(!thermalProtection99)}
              className={`relative inline-flex h-6 w-12 items-center rounded-full transition-colors cursor-pointer border shrink-0 ${
                thermalProtection99 ? 'bg-blue-600 border-blue-400' : 'bg-slate-800 border-slate-700'
              }`}
            >
              <span className={`inline-block h-4 w-4 transform rounded-full bg-white transition-transform ${thermalProtection99 ? 'translate-x-7' : 'translate-x-1'}`} />
            </button>
          </div>

          {/* Toggle 4: GameDVR */}
          <div className="p-3.5 rounded-xl glass-subpanel flex items-center justify-between gap-3">
            <div className="space-y-0.5">
              <span className="text-xs font-bold text-slate-100 block">Отключение GameDVR / Xbox Bar</span>
              <span className="text-[11px] text-slate-400 block leading-tight">Снятие фонового захвата экрана для отклика мыши 1:1.</span>
            </div>
            <button
              type="button"
              role="switch"
              aria-checked={disableGameDvr}
              data-htip="games_switch_gamedvr"
              onClick={() => onToggleGameDvr(!disableGameDvr)}
              className={`relative inline-flex h-6 w-12 items-center rounded-full transition-colors cursor-pointer border shrink-0 ${
                disableGameDvr ? 'bg-blue-600 border-blue-400' : 'bg-slate-800 border-slate-700'
              }`}
            >
              <span className={`inline-block h-4 w-4 transform rounded-full bg-white transition-transform ${disableGameDvr ? 'translate-x-7' : 'translate-x-1'}`} />
            </button>
          </div>
        </div>

        <div className="pt-2 flex justify-end">
          <button
            onClick={onApplySteamDiscordPriority}
            data-htip="games_btn_steam_discord"
            className={`px-4 py-2.5 rounded-xl text-xs font-bold flex items-center gap-2 transition-all cursor-pointer ${
              steamDiscordPriorityApplied
                ? 'bg-emerald-600 text-slate-950 shadow-md'
                : 'bg-blue-600 hover:bg-blue-500 text-white'
            }`}
          >
            <Headphones className="w-4 h-4" />
            <span>{steamDiscordPriorityApplied ? '✓ Приоритет игр над Steam/Discord активен' : 'Сделать игры главнее Steam и Discord'}</span>
          </button>
        </div>
      </div>

      {/* PART 3: FACEIT READINESS CHECKS */}
      <div className="glass-panel rounded-2xl p-5 space-y-3">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
          <div>
            <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <ShieldCheck className="w-4.5 h-4.5 text-emerald-400" />
              <span>Готовность к FACEIT Anti-Cheat</span>
            </h3>
            <p className="text-xs text-slate-400">Проверка Secure Boot, TPM 2.0 и типа подключения для игры на FACEIT.</p>
          </div>
          {specs.source !== 'windows_report' && (
            <button
              onClick={onOpenImportModal}
              data-htip="cs2_btn_read_faceit_wmi"
              className="px-3 py-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-200 border border-white/10 text-xs font-semibold flex items-center gap-1.5 cursor-pointer shrink-0"
            >
              <Upload className="w-3.5 h-3.5 text-blue-400" />
              <span>Загрузить отчет WMI ПК</span>
            </button>
          )}
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
          <div className={`p-3.5 rounded-xl border ${sbOk ? 'bg-emerald-950/20 border-emerald-500/35' : 'bg-rose-950/25 border-rose-500/35'}`}>
            <span className="text-[10.5px] font-mono text-slate-400 block">1. Secure Boot</span>
            <div className={`text-sm font-bold mt-1 ${sbOk ? 'text-emerald-400' : 'text-rose-400'}`}>
              {sbOk ? 'ВКЛЮЧЁН (Готов)' : sbUnknown ? 'НЕ ПОДТВЕРЖДЁН' : 'ВЫКЛЮЧЕН'}
            </div>
          </div>
          <div className={`p-3.5 rounded-xl border ${tpmOk ? 'bg-emerald-950/20 border-emerald-500/35' : 'bg-rose-950/25 border-rose-500/35'}`}>
            <span className="text-[10.5px] font-mono text-slate-400 block">2. TPM 2.0 (fTPM / PTT)</span>
            <div className={`text-sm font-bold mt-1 ${tpmOk ? 'text-emerald-400' : 'text-rose-400'}`}>
              {tpmOk ? 'TPM 2.0 АКТИВЕН' : tpmUnknown ? 'НЕ ПОДТВЕРЖДЁН' : 'ОТКЛЮЧЁН'}
            </div>
          </div>
          <div className={`p-3.5 rounded-xl border ${netCableOk ? 'bg-emerald-950/20 border-emerald-500/35' : 'bg-amber-950/25 border-amber-500/35'}`}>
            <span className="text-[10.5px] font-mono text-slate-400 block">3. Тип сети</span>
            <div className={`text-sm font-bold mt-1 ${netCableOk ? 'text-emerald-400' : 'text-amber-400'}`}>
              {netCableOk ? 'Кабель Ethernet LAN' : specs.networkType}
            </div>
          </div>
        </div>
      </div>

      {/* PART 3.5: INTEL PRESENTMON CSV BEFORE/AFTER ANALYZER */}
      <PresentMonAnalyzerCard onLog={onLog} />

      {/* PART 4: AUTOEXEC & VIDEO CONFIG EDITOR + STEAM LAUNCH */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        {/* Config Editor (7 cols) */}
        <div className="lg:col-span-7 glass-panel rounded-2xl p-5 flex flex-col justify-between space-y-3">
          <div className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-1.5 bg-[#0B0F19]/80 p-1 rounded-xl border border-white/10">
                <button
                  onClick={() => setEditorTab('autoexec')}
                  data-htip="cs2_tab_autoexec"
                  className={`px-2.5 py-1 rounded-lg text-xs font-bold transition-all cursor-pointer ${editorTab === 'autoexec' ? 'bg-blue-600 text-white' : 'text-slate-400 hover:text-slate-200'}`}
                >
                  autoexec.cfg
                </button>
                <button
                  onClick={() => setEditorTab('video')}
                  data-htip="cs2_tab_video"
                  className={`px-2.5 py-1 rounded-lg text-xs font-bold transition-all cursor-pointer ${editorTab === 'video' ? 'bg-blue-600 text-white' : 'text-slate-400 hover:text-slate-200'}`}
                >
                  cs2_video.txt ({hardwareTier})
                </button>
              </div>

              <div className="flex flex-wrap items-center gap-1.5">
                <button
                  onClick={() => handleSelectPreset('best_for_pc')}
                  data-htip="cs2_preset_best"
                  className={`px-2.5 py-1 rounded-lg text-xs font-bold transition-all cursor-pointer border flex items-center gap-1 ${
                    selectedPreset === 'best_for_pc'
                      ? 'bg-emerald-700/60 text-emerald-100 border-emerald-400'
                      : 'bg-emerald-900/40 text-emerald-300 border-emerald-600/60 hover:bg-emerald-800/50'
                  }`}
                >
                  <Flame className="w-3.5 h-3.5 text-emerald-300" />
                  <span>Лучший под мой ПК</span>
                </button>
                <button
                  onClick={() => handleSelectPreset('max_fps')}
                  data-htip="cs2_preset_max_fps"
                  className={`px-2.5 py-1 rounded-lg text-xs font-bold transition-all cursor-pointer border flex items-center gap-1 ${
                    selectedPreset === 'max_fps'
                      ? 'bg-amber-600/50 text-amber-100 border-amber-400'
                      : 'bg-amber-950/50 text-amber-300 border-amber-500/50 hover:bg-amber-900/50'
                  }`}
                >
                  <Zap className="w-3.5 h-3.5 text-amber-300" />
                  <span>Макс. FPS (без лимита)</span>
                </button>
                <button
                  onClick={() => handleSelectPreset('low_end_pc')}
                  data-htip="cs2_preset_low_end"
                  className={`px-2.5 py-1 rounded-lg text-xs font-bold transition-all cursor-pointer border flex items-center gap-1 ${
                    selectedPreset === 'low_end_pc'
                      ? 'bg-violet-600/50 text-violet-100 border-violet-400'
                      : 'bg-violet-950/50 text-violet-300 border-violet-500/50 hover:bg-violet-900/50'
                  }`}
                >
                  <Gauge className="w-3.5 h-3.5 text-violet-300" />
                  <span>Слабый ПК (i5 5-го пок.)</span>
                </button>
              </div>
            </div>

            {/* Pro Players Configs */}
            <div className="p-3 rounded-xl glass-subpanel space-y-2">
              <span className="text-[11px] font-mono font-bold text-rose-300 flex items-center gap-1.5">
                <Crosshair className="w-3.5 h-3.5" />
                <span>Конфиги ПРО-игроков (прицел, sens, viewmodel, звук):</span>
              </span>
              <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-1.5">
                {PRO_CROSSHAIR_PRESETS.map((pro) => (
                  <button
                    key={pro.key}
                    onClick={() => handleInsertProCrosshair(pro.key)}
                    data-htip="cs2_pro_player"
                    className={`px-2.5 py-1.5 rounded-lg text-xs font-bold border transition-all cursor-pointer ${selectedProCrosshair === pro.key ? 'bg-rose-600 text-white border-rose-400' : 'bg-slate-900 hover:bg-slate-800 text-slate-100 border-white/10'}`}
                  >
                    {pro.playerName}
                  </button>
                ))}
              </div>
            </div>

            <textarea
              value={editorTab === 'autoexec' ? editorText : videoText}
              onChange={(e) => (editorTab === 'autoexec' ? setEditorText(e.target.value) : setVideoText(e.target.value))}
              rows={9}
              spellCheck={false}
              className="w-full p-3 rounded-xl bg-[#0B0F19]/90 border border-white/10 text-blue-300 font-mono text-xs leading-relaxed focus:outline-none focus:border-blue-500 resize-y"
            />
          </div>

          <div className="flex flex-col sm:flex-row gap-2">
            <button
              onClick={handleSaveToFolder}
              data-htip="cs2_btn_save_cfg"
              className="flex-1 py-2.5 px-4 rounded-xl bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-lg shadow-emerald-500/20"
            >
              {savedSuccess ? <Check className="w-4 h-4" /> : <Download className="w-4 h-4" />}
              <span>{savedSuccess ? 'Сохранено!' : `Сохранить ${editorTab === 'autoexec' ? 'autoexec.cfg' : 'cs2_video.txt'}`}</span>
            </button>
            <button
              onClick={handleExportProfileJson}
              data-htip="cs2_btn_export_json"
              className="px-3 py-2.5 rounded-xl bg-slate-900 hover:bg-slate-800 text-blue-300 border border-white/10 text-xs font-bold flex items-center justify-center gap-1.5 cursor-pointer"
            >
              <FileJson className="w-3.5 h-3.5" />
              <span>Экспорт .json</span>
            </button>
            <button
              onClick={() => importFileRef.current?.click()}
              data-htip="cs2_btn_import_json"
              className="px-3 py-2.5 rounded-xl bg-slate-900 hover:bg-slate-800 text-slate-200 border border-white/10 text-xs font-bold flex items-center justify-center gap-1.5 cursor-pointer"
            >
              <Upload className="w-3.5 h-3.5" />
              <span>Импорт</span>
            </button>
            <input ref={importFileRef} type="file" accept=".json" onChange={handleImportProfileJson} className="hidden" />
          </div>
        </div>

        {/* Safe Steam Launch Options & GPU High-Perf (5 cols) */}
        <div className="lg:col-span-5 flex flex-col justify-between gap-4">
          <div className="glass-panel rounded-2xl p-5 space-y-3">
            <div>
              <h3 className="text-sm font-bold text-slate-100">Безопасные параметры запуска Steam</h3>
              <p className="text-[11px] text-slate-400">Только проверенные флаги без конфликтных -high / -threads.</p>
            </div>

            <div className="space-y-2 text-xs">
              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input type="checkbox" checked={optConsole} onChange={(e) => setOptConsole(e.target.checked)} className="rounded accent-blue-600" />
                <span><code className="text-emerald-400 font-mono">-console</code> — консоль разработчика</span>
              </label>
              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input type="checkbox" checked={optNojoy} onChange={(e) => setOptNojoy(e.target.checked)} className="rounded accent-blue-600" />
                <span><code className="text-emerald-400 font-mono">-nojoy</code> — отключить джойстики</span>
              </label>
              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input type="checkbox" checked={optExecAutoexec} onChange={(e) => setOptExecAutoexec(e.target.checked)} className="rounded accent-blue-600" />
                <span><code className="text-emerald-400 font-mono">+exec autoexec.cfg</code> — автозагрузка конфига</span>
              </label>
              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={optUncapFps}
                  onChange={(e) => {
                    setOptUncapFps(e.target.checked);
                    if (e.target.checked) setLaunchFpsMax(0);
                  }}
                  className="rounded accent-amber-500"
                />
                <span><code className="text-amber-400 font-mono">+fps_max 0</code> — снять лимит FPS (максимум ПК)</span>
              </label>
            </div>

            <div className="p-2.5 rounded-xl bg-slate-950 border border-white/10 font-mono text-xs text-emerald-400 break-all">
              {launchString}
            </div>

            <button
              onClick={handleCopyLaunch}
              data-htip="cs2_btn_copy_launch"
              className="w-full py-2 px-3 rounded-xl bg-blue-600/20 hover:bg-blue-600 text-blue-300 hover:text-white border border-blue-500/40 text-xs font-bold flex items-center justify-center gap-1.5 transition-all cursor-pointer"
            >
              {copiedLaunch ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
              <span>{copiedLaunch ? 'Скопировано!' : 'Копировать параметры запуска'}</span>
            </button>
          </div>

          <div className="glass-panel rounded-2xl p-5 space-y-3">
            <div>
              <h3 className="text-sm font-bold text-slate-100">Видеокарта High Performance (cs2.exe)</h3>
              <p className="text-xs text-slate-400">Привязывает игру к дискретной GPU без рискованных твиков драйвера.</p>
            </div>
            <button
              onClick={onBoostCs2}
              data-htip="cs2_btn_gpu_highperf"
              className={`w-full py-3 px-4 rounded-xl font-extrabold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer ${
                cs2Boosted ? 'bg-emerald-500 text-slate-950 shadow-md' : 'bg-blue-600 hover:bg-blue-500 text-white'
              }`}
            >
              <Check className="w-4 h-4" />
              <span>{cs2Boosted ? 'GPU High-Perf активна ✓' : 'Привязать cs2.exe к дискретной GPU'}</span>
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};
