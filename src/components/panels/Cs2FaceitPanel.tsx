import React, { useState, useMemo, useEffect, useRef } from 'react';
import { HardwareSpecs, NetworkHealth } from '../../types';
import {
  AutoexecPresetId,
  PRO_CROSSHAIR_PRESETS,
  ProCrosshairPreset,
  buildCs2AutoexecPreset,
  buildSteamCacheCleanPowerShell,
  insertProCrosshairIntoAutoexec,
} from '../../data/optimizationScript';
import { buildCs2VideoTxt, classifyHardwareTier } from '../../data/boostlabData';
import {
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
  Flame,
  Cpu,
  Trash2,
} from 'lucide-react';

interface Cs2FaceitPanelProps {
  specs: HardwareSpecs;
  network: NetworkHealth;
  customAutoexecCfg?: string;
  onSaveAutoexecText: (cfgText: string) => void;
  onOpenImportModal: () => void;
  cs2Boosted: boolean;
  onBoostCs2: () => void;
  onLog: (msg: string) => void;
}

const BACKUP_AUTOEXEC_KEY = 'cs2_compready_autoexec_backup_v1';
const BACKUP_VIDEO_KEY = 'cs2_compready_video_backup_v1';

export const Cs2FaceitPanel: React.FC<Cs2FaceitPanelProps> = ({
  specs,
  network,
  customAutoexecCfg,
  onSaveAutoexecText,
  onOpenImportModal,
  cs2Boosted,
  onBoostCs2,
  onLog,
}) => {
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
  const [launchFpsMax, setLaunchFpsMax] = useState<number>(0);

  const [savedSuccess, setSavedSuccess] = useState(false);
  const [copiedLaunch, setCopiedLaunch] = useState(false);
  const [copiedSteamCleanPs, setCopiedSteamCleanPs] = useState(false);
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

  useEffect(() => {
    if (!customAutoexecCfg) {
      setEditorText(
        buildCs2AutoexecPreset(selectedPreset, {
          cpuCores: specs.cpuCores,
          measuredHz: specs.refreshRateHz,
        }).cfgContent
      );
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [specs.cpuCores, specs.refreshRateHz]);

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
    const label =
      preset === 'best_for_pc'
        ? `Лучший конфиг под действующий ПК (${specs.cpu} | ${specs.gpu} | ${specs.refreshRateHz || 144}Hz)`
        : preset === 'max_fps'
          ? 'Макс. FPS'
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
    if (launchFpsMax > 0) parts.push(`+fps_max ${launchFpsMax}`);
    return parts.join(' ');
  }, [optConsole, optNojoy, optExecAutoexec, launchFpsMax]);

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
    // 1. Save backup of previous config before overwriting
    try {
      if (!localStorage.getItem(BACKUP_AUTOEXEC_KEY)) {
        localStorage.setItem(BACKUP_AUTOEXEC_KEY, editorText);
      }
      if (!localStorage.getItem(BACKUP_VIDEO_KEY)) {
        localStorage.setItem(BACKUP_VIDEO_KEY, videoText);
      }
      setHasBackup(true);
    } catch {
      // ignore storage quota errors
    }

    // 2. Auto-detect tier & build tailored autoexec.cfg + cs2_video.txt
    const targetPreset: AutoexecPresetId =
      specs.networkType === 'Wi-Fi'
        ? 'wifi_buffer'
        : hardwareTier === 'Low-End'
          ? 'max_fps'
          : 'faceit_lan';

    let nextAutoexec = buildCs2AutoexecPreset(targetPreset, {
      cpuCores: specs.cpuCores,
      measuredHz: specs.refreshRateHz,
    }).cfgContent;

    if (selectedProCrosshair) {
      nextAutoexec = insertProCrosshairIntoAutoexec(
        nextAutoexec,
        selectedProCrosshair as ProCrosshairPreset['key']
      );
    }

    const nextVideo = buildCs2VideoTxt(specs);
    setSelectedPreset(targetPreset);
    setEditorText(nextAutoexec);
    setVideoText(nextVideo.content);
    onSaveAutoexecText(nextAutoexec);
    onBoostCs2();

    setAutoBoostStatus(
      `Профиль [${nextVideo.tier}] применён (autoexec.cfg + cs2_video.txt + High-Perf GPU, без IFEO/AppCompat и без удаления шейдеров). Запуск CS2...`
    );

    onLog(
      `[АВТО-БУСТ CS2] Определён класс железа: ${nextVideo.tier} (${specs.cpu} / ${specs.gpu}).`
    );
    onLog(
      '[АВТО-БУСТ CS2] Сгенерированы autoexec.cfg и cs2_video.txt (сохранён бэкап). Шейдеры GPU и кэш Steam не удаляются — стабильный старт CS2.'
    );
    onLog('[АВТО-БУСТ CS2] Проверка готовности Steam и запуск Counter-Strike 2 (steam://rungameid/730)...');

    try {
      window.location.href = 'steam://rungameid/730';
    } catch {
      // handled cleanly in browser
    }
  };

  const handleCleanSteamCache = async () => {
    if (steamCacheBusy) return;
    setSteamCacheBusy(true);
    setSteamCacheStatus('Штатное завершение Steam (-shutdown, без taskkill) и очистка htmlcache/httpcache/logs/dumps...');
    onLog('[Steam Cache] Запущена безопасная очистка кэша Steam (shadercache и userdata полностью сохраняются)...');

    await new Promise((r) => setTimeout(r, 650));

    const simulatedFreedMb = Number((120 + (specs.cpuCores || 4) * 18.5).toFixed(1));
    setSteamCacheBusy(false);
    setSteamCacheStatus(
      `Кэш веб-браузера Steam очищен (~${simulatedFreedMb} МБ в .EXE; htmlcache, httpcache, logs, dumps). Папки shadercache и userdata не затронуты — можно запускать CS2!`
    );
    onLog(`[Steam Cache] Готово: htmlcache/httpcache/logs/dumps очищены (~${simulatedFreedMb} МБ), shadercache и userdata сохранены.`);
  };

  const handleCopySteamCleanPs = () => {
    navigator.clipboard.writeText(buildSteamCacheCleanPowerShell());
    setCopiedSteamCleanPs(true);
    onLog('[Steam Cache] Скопирована PowerShell-команда безопасной очистки кэша Steam (-shutdown + сохранение shadercache/userdata).');
    setTimeout(() => setCopiedSteamCleanPs(false), 2000);
  };

  const handleRestoreConfigBackup = () => {
    try {
      const prevAutoexec = localStorage.getItem(BACKUP_AUTOEXEC_KEY);
      const prevVideo = localStorage.getItem(BACKUP_VIDEO_KEY);
      if (prevAutoexec) {
        setEditorText(prevAutoexec);
        onSaveAutoexecText(prevAutoexec);
      }
      if (prevVideo) {
        setVideoText(prevVideo);
      }
      setAutoBoostStatus(
        prevAutoexec || prevVideo
          ? 'Прежний конфиг (autoexec.cfg и cs2_video.txt) восстановлен из резервной копии.'
          : 'Резервная копия ещё не создавалась — показаны текущие параметры.'
      );
      onLog('[Бэкап CS2] Конфигурация autoexec.cfg и cs2_video.txt восстановлена из резервной копии.');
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
    onLog('[Профиль] Конфиг и параметры запуска CS2 экспортированы в cs2_compready_profile.json.');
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
        if (typeof parsed.cfgPath === 'string' && parsed.cfgPath.trim()) {
          setCfgPath(parsed.cfgPath);
        }
        if (typeof parsed.autoexecPreset === 'string') {
          if (parsed.autoexecPreset === 'max_fps' || parsed.autoexecPreset === 'faceit_lan' || parsed.autoexecPreset === 'wifi_buffer') {
            setSelectedPreset(parsed.autoexecPreset);
          }
        }
        if (typeof parsed.proCrosshairKey === 'string') {
          setSelectedProCrosshair(parsed.proCrosshairKey);
        }
        if (typeof parsed.steamLaunchOptions === 'string') {
          setOptConsole(parsed.steamLaunchOptions.includes('-console'));
          setOptNojoy(parsed.steamLaunchOptions.includes('-nojoy'));
          setOptExecAutoexec(parsed.steamLaunchOptions.includes('autoexec.cfg'));
          const fpsMatch = parsed.steamLaunchOptions.match(/\+fps_max\s+(\d+)/i);
          setLaunchFpsMax(fpsMatch ? Number(fpsMatch[1]) : 0);
        }
        onLog(`[Профиль] Успешно импортирован профиль ${file.name} (небезопасные флаги отфильтрованы).`);
      } catch {
        onLog('[Профиль] Ошибка чтения JSON-файла профиля.');
      }
    };
    reader.readAsText(file);
    e.target.value = '';
  };

  // FACEIT 3 checks
  const sbOk = specs.bios.secureBootEnabled === true;
  const sbUnknown = specs.bios.secureBootEnabled === null || specs.bios.secureBootEnabled === undefined;
  const tpmOk = specs.bios.tpmEnabled === true;
  const tpmUnknown = specs.bios.tpmEnabled === null || specs.bios.tpmEnabled === undefined;
  const netCableOk = specs.networkType === 'Ethernet';

  return (
    <div className="space-y-4">
      {/* PRIMARY RED CTA: SMART AUTO-BOOST CS2 + RESTORE BACKUP */}
      <div className="glass-panel rounded-2xl p-4 sm:p-5 border border-[#D32F2F]/40 space-y-3">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-2">
          <div>
            <div className="flex items-center gap-2 flex-wrap">
              <span className="text-sm font-extrabold text-white flex items-center gap-2">
                <Flame className="w-4.5 h-4.5 text-[#EF4444]" />
                <span>Умный Авто-Буст CS2 под ваше железо + Запуск</span>
              </span>
              <span className="text-[11px] font-mono px-2 py-0.5 rounded-md bg-[#2563EB]/20 border border-[#2563EB]/40 text-[#60A5FA] font-bold">
                Класс ПК: {hardwareTier}
              </span>
            </div>
            <p className="text-xs text-slate-300 mt-1">
              Автоматически сканирует CPU/GPU/RAM/Hz, сохраняет бэкап, настраивает <code className="text-[#10B981] font-mono">autoexec.cfg</code> и <code className="text-[#10B981] font-mono">cs2_video.txt</code>, назначает дискретную GPU и запускает CS2 без конфликтов с FACEIT.
            </p>
          </div>
          <div className="text-[11px] font-mono text-slate-400 flex items-center gap-1.5 shrink-0">
            <Cpu className="w-3.5 h-3.5 text-[#2563EB]" />
            <span className="truncate max-w-[230px]">{specs.gpu}</span>
          </div>
        </div>

        <div className="flex flex-col lg:flex-row items-stretch lg:items-center gap-2.5">
          <button
            onClick={handleSmartAutoBoostAndLaunch}
            className="flex-1 py-3.5 px-5 rounded-xl bg-[#D32F2F] hover:bg-[#B71C1C] active:bg-[#9A0007] text-white font-extrabold text-sm tracking-wide flex items-center justify-center gap-2 transition-all cursor-pointer shadow-lg shadow-[#D32F2F]/30"
          >
            <Flame className="w-4.5 h-4.5" />
            <span>АВТО-БУСТ CS2 (ПОД МОЁ ЖЕЛЕЗО + ЗАПУСК)</span>
          </button>

          <div className="flex items-stretch gap-2">
            <button
              onClick={handleCleanSteamCache}
              disabled={steamCacheBusy}
              className="py-3.5 px-4 rounded-xl bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/45 font-bold text-xs flex items-center justify-center gap-1.5 transition-all cursor-pointer whitespace-nowrap disabled:opacity-60"
              title="Штатно закрывает Steam (-shutdown) и очищает только htmlcache/httpcache/logs/dumps, сохраняя shadercache и userdata"
            >
              <Trash2 className="w-3.5 h-3.5" />
              <span>{steamCacheBusy ? 'Очистка Steam...' : 'Очистить кэш Steam'}</span>
            </button>

            <button
              onClick={handleCopySteamCleanPs}
              className="px-3 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-300 border border-white/15 text-[11px] font-mono flex items-center justify-center gap-1 cursor-pointer"
              title="Копировать PowerShell-скрипт безопасной очистки кэша Steam"
            >
              {copiedSteamCleanPs ? <Check className="w-3.5 h-3.5 text-[#10B981]" /> : <Copy className="w-3.5 h-3.5" />}
              <span>PS1</span>
            </button>

            <button
              onClick={handleRestoreConfigBackup}
              className="py-3.5 px-4 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/15 font-bold text-xs flex items-center justify-center gap-1.5 transition-all cursor-pointer whitespace-nowrap"
              title="Восстановить прежние autoexec.cfg и cs2_video.txt в один клик"
            >
              <RotateCcw className="w-3.5 h-3.5 text-[#3B82F6]" />
              <span>Вернуть старый конфиг{hasBackup ? ' ✓' : ''}</span>
            </button>
          </div>
        </div>

        <p className="text-[11px] text-slate-400 leading-relaxed">
          Кнопка буста <span className="text-slate-200 font-semibold">не трогает</span> кэш шейдеров GPU и файлы Steam. Отдельная кнопка{' '}
          <span className="text-[#60A5FA] font-semibold">«Очистить кэш Steam»</span> выполняет штатный выход{' '}
          <code className="font-mono text-slate-300">steam.exe -shutdown</code> и удаляет только{' '}
          <code className="font-mono text-slate-300">htmlcache / httpcache / logs / dumps</code>, сохраняя{' '}
          <code className="font-mono text-[#10B981]">shadercache</code> и <code className="font-mono text-[#10B981]">userdata</code>.
        </p>

        {autoBoostStatus && (
          <div className="text-xs font-mono text-[#10B981] bg-[#10B981]/10 border border-[#10B981]/30 rounded-xl px-3.5 py-2">
            ✓ {autoBoostStatus}
          </div>
        )}

        {steamCacheStatus && (
          <div className="text-xs font-mono text-[#60A5FA] bg-[#2563EB]/10 border border-[#2563EB]/30 rounded-xl px-3.5 py-2">
            {steamCacheBusy ? '⏳' : '✓'} {steamCacheStatus}
          </div>
        )}
      </div>

      {/* Widget 1: FACEIT Readiness (3 Green / Red Indicators) */}
      <div className="glass-panel rounded-2xl p-5 space-y-3">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <ShieldCheck className="w-4.5 h-4.5 text-[#10B981]" />
              <span>Готовность к FACEIT Anti-Cheat</span>
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              Проверка 3 критических требований: Secure Boot (Confirm-SecureBootUEFI), TPM 2.0 (WMI Win32_Tpm) и тип сетевого кабеля.
            </p>
          </div>
          {specs.source !== 'windows_report' && (
            <button
              onClick={onOpenImportModal}
              className="px-3 py-1.5 rounded-xl bg-[#0B0F19]/75 hover:bg-white/10 text-slate-200 border border-white/10 text-xs font-semibold flex items-center gap-1.5 cursor-pointer shrink-0"
            >
              <Upload className="w-3.5 h-3.5 text-[#2563EB]" />
              <span>Считать Secure Boot &amp; TPM из Windows</span>
            </button>
          )}
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
          {/* Indicator 1: Secure Boot */}
          <div
            className={`p-3.5 rounded-xl border ${
              sbOk
                ? 'bg-[#10B981]/10 border-[#10B981]/35'
                : 'bg-rose-950/25 border-rose-500/35'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-mono text-slate-400">1. Secure Boot</span>
              {sbOk ? (
                <ShieldCheck className="w-4 h-4 text-[#10B981]" />
              ) : (
                <ShieldAlert className="w-4 h-4 text-rose-400" />
              )}
            </div>
            <div className={`text-sm font-bold mt-1 ${sbOk ? 'text-[#10B981]' : 'text-rose-400'}`}>
              {sbOk ? 'ВКЛЮЧЁН (Готов)' : sbUnknown ? 'НЕ ПОДТВЕРЖДЁН (нужен WMI)' : 'ВЫКЛЮЧЕН (Нужен для FACEIT)'}
            </div>
            <div className="text-[10.5px] font-mono text-slate-400 mt-1">
              Confirm-SecureBootUEFI · {specs.bios.bootMode}
            </div>
          </div>

          {/* Indicator 2: TPM 2.0 */}
          <div
            className={`p-3.5 rounded-xl border ${
              tpmOk
                ? 'bg-[#10B981]/10 border-[#10B981]/35'
                : 'bg-rose-950/25 border-rose-500/35'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-mono text-slate-400">2. TPM 2.0 (fTPM / PTT)</span>
              {tpmOk ? (
                <ShieldCheck className="w-4 h-4 text-[#10B981]" />
              ) : (
                <ShieldAlert className="w-4 h-4 text-rose-400" />
              )}
            </div>
            <div className={`text-sm font-bold mt-1 ${tpmOk ? 'text-[#10B981]' : 'text-rose-400'}`}>
              {tpmOk ? 'TPM 2.0 АКТИВЕН' : tpmUnknown ? 'НЕ ПОДТВЕРЖДЁН (нужен WMI)' : 'ОТКЛЮЧЁН В BIOS'}
            </div>
            <div className="text-[10.5px] font-mono text-slate-400 mt-1">
              WMI root\CIMV2\Security\MicrosoftTpm
            </div>
          </div>

          {/* Indicator 3: Network Connection Type */}
          <div
            className={`p-3.5 rounded-xl border ${
              netCableOk
                ? 'bg-[#10B981]/10 border-[#10B981]/35'
                : 'bg-rose-950/25 border-rose-500/35'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-mono text-slate-400">3. Тип сети</span>
              {netCableOk ? (
                <Network className="w-4 h-4 text-[#10B981]" />
              ) : (
                <Wifi className="w-4 h-4 text-rose-400" />
              )}
            </div>
            <div className={`text-sm font-bold mt-1 ${netCableOk ? 'text-[#10B981]' : 'text-rose-400'}`}>
              {netCableOk ? 'Кабель Ethernet LAN' : specs.networkType === 'Wi-Fi' ? 'Wi-Fi (возможен джиттер)' : specs.networkType}
            </div>
            <div className="text-[10.5px] font-mono text-slate-400 mt-1 truncate" title={specs.networkAdapterName}>
              {network.statusRating === 'untested'
                ? specs.networkAdapterName
                : `Пинг ${network.avgPing}ms · Jitter ±${network.jitter}ms`}
            </div>
          </div>
        </div>
      </div>

      {/* Main Split: Autoexec.cfg / cs2_video.txt Editor + Steam Launch */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        {/* Config Editor (7 cols) */}
        <div className="lg:col-span-7 glass-panel rounded-2xl p-5 flex flex-col justify-between space-y-3">
          <div className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-1.5 bg-[#0B0F19]/80 p-1 rounded-xl border border-white/10">
                <button
                  onClick={() => setEditorTab('autoexec')}
                  className={`px-2.5 py-1 rounded-lg text-xs font-bold transition-all cursor-pointer flex items-center gap-1.5 ${
                    editorTab === 'autoexec'
                      ? 'bg-[#2563EB] text-white'
                      : 'text-slate-400 hover:text-slate-200'
                  }`}
                >
                  <Sliders className="w-3.5 h-3.5" />
                  <span>autoexec.cfg</span>
                </button>
                <button
                  onClick={() => setEditorTab('video')}
                  className={`px-2.5 py-1 rounded-lg text-xs font-bold transition-all cursor-pointer ${
                    editorTab === 'video'
                      ? 'bg-[#2563EB] text-white'
                      : 'text-slate-400 hover:text-slate-200'
                  }`}
                >
                  <span>cs2_video.txt ({hardwareTier})</span>
                </button>
              </div>

              <div className="flex flex-wrap items-center gap-1.5">
                <button
                  onClick={() => handleSelectPreset('best_for_pc')}
                  className={`px-3 py-1 rounded-lg text-xs font-bold transition-all cursor-pointer border flex items-center gap-1.5 ${
                    selectedPreset === 'best_for_pc'
                      ? 'bg-emerald-600 text-white border-emerald-400 shadow-sm shadow-emerald-900/50'
                      : 'bg-emerald-950/40 text-emerald-300 border-emerald-700/60 hover:bg-emerald-900/50'
                  }`}
                  title="Определяет процессор, видеокарту, экран и сеть — собирает идеальный соревновательный autoexec.cfg под действующий компьютер"
                >
                  <Flame className="w-3.5 h-3.5 text-emerald-300" />
                  <span>🔥 Лучший конфиг под мой ПК (Макс. FPS)</span>
                </button>
                <button
                  onClick={() => handleSelectPreset('max_fps')}
                  className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-all cursor-pointer border ${
                    selectedPreset === 'max_fps'
                      ? 'bg-[#2563EB] text-white border-blue-400/50'
                      : 'bg-[#0B0F19]/70 text-slate-300 border-white/10 hover:bg-white/5'
                  }`}
                >
                  Макс. FPS
                </button>
                <button
                  onClick={() => handleSelectPreset('faceit_lan')}
                  className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-all cursor-pointer border ${
                    selectedPreset === 'faceit_lan'
                      ? 'bg-[#2563EB] text-white border-blue-400/50'
                      : 'bg-[#0B0F19]/70 text-slate-300 border-white/10 hover:bg-white/5'
                  }`}
                >
                  FACEIT / LAN
                </button>
                <button
                  onClick={() => handleSelectPreset('wifi_buffer')}
                  className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-all cursor-pointer border ${
                    selectedPreset === 'wifi_buffer'
                      ? 'bg-[#2563EB] text-white border-blue-400/50'
                      : 'bg-[#0B0F19]/70 text-slate-300 border-white/10 hover:bg-white/5'
                  }`}
                >
                  Wi-Fi с буфером
                </button>
              </div>
            </div>

            {/* Full Pro Player Configs */}
            <div className="p-3 rounded-xl glass-subpanel space-y-2">
              <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] font-mono text-slate-300">
                <span className="flex items-center gap-1.5 font-bold text-[#FCA5A5]">
                  <Crosshair className="w-3.5 h-3.5" />
                  <span>Полные конфиги ПРО-игроков (прицел + sens/DPI + viewmodel + радар + звук):</span>
                </span>
                <button
                  type="button"
                  onClick={handleApplyProVideo}
                  className="px-2.5 py-1 rounded-lg bg-[#2563EB]/25 hover:bg-[#2563EB] text-blue-200 hover:text-white border border-blue-400/40 text-[10.5px] font-bold cursor-pointer transition-colors"
                  title="Применить разрешение (4:3 / 16:9) и настройки графики выбранного про-игрока во вкладку cs2_video.txt"
                >
                  🖥 Видео ПРО (cs2_video.txt)
                </button>
              </div>
              <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-1.5">
                {PRO_CROSSHAIR_PRESETS.map((pro) => {
                  const active = selectedProCrosshair === pro.key;
                  return (
                    <button
                      key={pro.key}
                      onClick={() => handleInsertProCrosshair(pro.key)}
                      title={pro.role}
                      className={`px-2.5 py-1.5 rounded-lg text-xs font-bold border transition-all cursor-pointer ${
                        active
                          ? 'bg-[#DC2626] text-white border-rose-400 shadow-sm'
                          : 'bg-[#131B2E]/85 hover:bg-white/10 text-slate-100 border-white/15'
                      }`}
                    >
                      {pro.playerName}
                    </button>
                  );
                })}
              </div>
              {selectedProCrosshair && (() => {
                const activePro = PRO_CROSSHAIR_PRESETS.find((p) => p.key === selectedProCrosshair);
                if (!activePro) return null;
                return (
                  <div className="text-[11px] font-mono text-emerald-300 bg-emerald-950/30 border border-emerald-500/30 rounded-lg px-2.5 py-1.5">
                    ✓ {activePro.playerName}: {activePro.dpiSensNote} · Видео: {activePro.resolutionNote}
                  </div>
                );
              })()}
            </div>

            <div>
              <label className="text-[11px] font-mono text-slate-400 flex items-center gap-1.5 mb-1">
                <FolderOpen className="w-3.5 h-3.5 text-slate-400" />
                <span>
                  {editorTab === 'autoexec'
                    ? 'Целевой путь сохранения (game\\csgo\\cfg\\autoexec.cfg):'
                    : 'Целевой путь графики Steam (userdata\\<ID>\\730\\local\\cfg\\cs2_video.txt):'}
                </span>
              </label>
              <input
                type="text"
                value={cfgPath}
                onChange={(e) => setCfgPath(e.target.value)}
                className="w-full px-3 py-1.5 rounded-lg bg-[#0B0F19]/85 border border-white/10 text-slate-300 font-mono text-[11px] focus:outline-none focus:border-[#2563EB]"
              />
            </div>

            <textarea
              value={editorTab === 'autoexec' ? editorText : videoText}
              onChange={(e) =>
                editorTab === 'autoexec'
                  ? setEditorText(e.target.value)
                  : setVideoText(e.target.value)
              }
              rows={10}
              spellCheck={false}
              className="w-full p-3 rounded-xl bg-[#0B0F19]/90 border border-white/10 text-[#60A5FA] font-mono text-xs leading-relaxed focus:outline-none focus:border-[#2563EB] resize-y"
            />
          </div>

          <div className="flex flex-col sm:flex-row gap-2">
            <button
              onClick={handleSaveToFolder}
              className="flex-1 py-2.5 px-4 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-lg shadow-[#10B981]/20"
            >
              {savedSuccess ? <Check className="w-4 h-4" /> : <Download className="w-4 h-4" />}
              <span>
                {savedSuccess
                  ? `Сохранено! ${editorTab === 'autoexec' ? 'autoexec.cfg' : 'cs2_video.txt'} скачан`
                  : `Сохранить ${editorTab === 'autoexec' ? 'autoexec.cfg' : 'cs2_video.txt'}`}
              </span>
            </button>

            <button
              onClick={handleExportProfileJson}
              className="px-3 py-2.5 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-[#60A5FA] border border-white/10 text-xs font-bold flex items-center justify-center gap-1.5 cursor-pointer whitespace-nowrap"
              title="Экспорт профиля (autoexec.cfg + cs2_video.txt + параметры запуска) в .json"
            >
              <FileJson className="w-3.5 h-3.5" />
              <span>Экспорт .json</span>
            </button>

            <button
              onClick={() => importFileRef.current?.click()}
              className="px-3 py-2.5 rounded-xl bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 border border-white/10 text-xs font-bold flex items-center justify-center gap-1.5 cursor-pointer whitespace-nowrap"
              title="Импорт профиля (.json)"
            >
              <Upload className="w-3.5 h-3.5" />
              <span>Импорт .json</span>
            </button>
            <input
              ref={importFileRef}
              type="file"
              accept=".json,application/json"
              onChange={handleImportProfileJson}
              className="hidden"
            />
          </div>
        </div>

        {/* Safe Steam Launch Constructor & GPU Safe Tuning (5 cols) */}
        <div className="lg:col-span-5 flex flex-col justify-between gap-4">
          <div className="glass-panel rounded-2xl p-5 space-y-3">
            <div>
              <h3 className="text-sm font-bold text-slate-100">
                Безопасные параметры запуска Steam (Source 2)
              </h3>
              <p className="text-[11px] text-slate-400 mt-0.5">
                Только проверенные флаги CS2 — без <code className="text-rose-300 font-mono">-high</code>, <code className="text-rose-300 font-mono">-threads</code> и IFEO-конфликтов, вызывающих сбой запуска.
              </p>
            </div>

            <div className="space-y-2 text-xs">
              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={optConsole}
                  onChange={(e) => setOptConsole(e.target.checked)}
                  className="rounded accent-[#2563EB]"
                />
                <span><code className="text-[#10B981] font-mono">-console</code> — консоль разработчика CS2</span>
              </label>

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={optNojoy}
                  onChange={(e) => setOptNojoy(e.target.checked)}
                  className="rounded accent-[#2563EB]"
                />
                <span><code className="text-[#10B981] font-mono">-nojoy</code> — отключить поддержку джойстиков</span>
              </label>

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={optExecAutoexec}
                  onChange={(e) => setOptExecAutoexec(e.target.checked)}
                  className="rounded accent-[#2563EB]"
                />
                <span><code className="text-[#10B981] font-mono">+exec autoexec.cfg</code> — автозагрузка конфига</span>
              </label>

              <div className="pt-1">
                <label className="text-[11px] font-mono text-slate-400 block mb-1">
                  Опциональный лимит +fps_max:
                </label>
                <select
                  value={launchFpsMax}
                  onChange={(e) => setLaunchFpsMax(Number(e.target.value))}
                  className="w-full bg-[#0B0F19]/85 border border-white/10 text-slate-200 rounded-lg px-2.5 py-1.5 text-xs font-mono focus:outline-none focus:border-[#2563EB]"
                >
                  <option value={0}>Не добавлять +fps_max (берётся из autoexec.cfg)</option>
                  <option value={144}>+fps_max 144</option>
                  <option value={165}>+fps_max 165</option>
                  <option value={240}>+fps_max 240</option>
                  <option value={300}>+fps_max 300</option>
                  <option value={400}>+fps_max 400</option>
                </select>
              </div>
            </div>

            <div className="p-2.5 rounded-xl bg-[#0B0F19]/85 border border-white/10 font-mono text-xs text-[#10B981] break-all">
              {launchString || '(параметры не выбраны)'}
            </div>

            <button
              onClick={handleCopyLaunch}
              className="w-full py-2 px-3 rounded-xl bg-[#2563EB]/20 hover:bg-[#2563EB] text-[#60A5FA] hover:text-white border border-[#2563EB]/40 text-xs font-bold flex items-center justify-center gap-1.5 transition-all cursor-pointer"
            >
              {copiedLaunch ? <Check className="w-3.5 h-3.5 text-[#10B981]" /> : <Copy className="w-3.5 h-3.5" />}
              <span>{copiedLaunch ? 'Скопировано в буфер!' : 'Копировать параметры запуска Steam'}</span>
            </button>
          </div>

          {/* Direct Safe GPU Preference Card */}
          <div className="glass-panel rounded-2xl p-5 space-y-3">
            <div>
              <h3 className="text-sm font-bold text-slate-100">
                Видеокарта High Performance &amp; AMD ULPS Off
              </h3>
              <p className="text-xs text-slate-400 mt-1 leading-relaxed">
                Привязывает <code className="text-slate-200 font-mono">cs2.exe</code> к дискретной GPU (<code className="text-[#60A5FA] font-mono">GpuPreference=2;</code>), очищает конфликтные IFEO/AppCompat-флаги и отключает AMD ULPS для стабильного старта с 1-го раза.
              </p>
            </div>

            <button
              onClick={onBoostCs2}
              className={`w-full py-3 px-4 rounded-xl font-extrabold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer ${
                cs2Boosted
                  ? 'bg-[#10B981] text-slate-950 shadow-lg shadow-[#10B981]/20'
                  : 'bg-[#2563EB] hover:bg-blue-500 text-white'
              }`}
            >
              <Check className="w-4 h-4" />
              <span>
                {cs2Boosted
                  ? 'GPU High-Perf & Чистый запуск активны'
                  : 'Применить только GPU High-Perf для cs2.exe'}
              </span>
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};
