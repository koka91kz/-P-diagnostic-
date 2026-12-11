import React, { useState, useMemo, useEffect, useRef } from 'react';
import { HardwareSpecs, NetworkHealth } from '../../types';
import {
  AutoexecPresetId,
  PRO_CROSSHAIR_PRESETS,
  ProCrosshairPreset,
  buildCs2AutoexecPreset,
  insertProCrosshairIntoAutoexec,
} from '../../data/optimizationScript';
import {
  ShieldCheck,
  ShieldAlert,
  Wifi,
  Network,
  Check,
  Copy,
  Download,
  Rocket,
  Sliders,
  Upload,
  FolderOpen,
  Crosshair,
  FileJson,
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

  const [selectedPreset, setSelectedPreset] = useState<AutoexecPresetId>(defaultPreset);
  const [selectedProCrosshair, setSelectedProCrosshair] = useState<string>('');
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

  // Safe Steam Launch Options (STRICTLY NO -high and NO -threads)
  const [optConsole, setOptConsole] = useState(true);
  const [optNojoy, setOptNojoy] = useState(true);
  const [optExecAutoexec, setOptExecAutoexec] = useState(true);
  const [launchFpsMax, setLaunchFpsMax] = useState<number>(0);

  const [savedSuccess, setSavedSuccess] = useState(false);
  const [copiedLaunch, setCopiedLaunch] = useState(false);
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
    let next = buildCs2AutoexecPreset(preset, {
      cpuCores: specs.cpuCores,
      measuredHz: specs.refreshRateHz,
    }).cfgContent;
    if (selectedProCrosshair) {
      next = insertProCrosshairIntoAutoexec(next, selectedProCrosshair as ProCrosshairPreset['key']);
    }
    setEditorText(next);
    const label =
      preset === 'max_fps'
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
    onLog(`[Прицел Pro] В autoexec.cfg добавлен прицел ${preset?.playerName} + viewmodel_fov 68.`);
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
    const blob = new Blob([editorText], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'autoexec.cfg';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);

    setSavedSuccess(true);
    onLog(`[autoexec.cfg] Конфиг сохранён (для папки ${cfgPath}) и добавлен в установщик .cmd.`);
    setTimeout(() => setSavedSuccess(false), 2500);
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
      autoexecPreset: selectedPreset,
      proCrosshairKey: selectedProCrosshair,
      steamLaunchOptions: launchString,
      cfgPath,
      autoexecContent: editorText,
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
      {/* Widget 1: FACEIT Readiness (3 Green / Red Indicators) */}
      <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 space-y-3">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <ShieldCheck className="w-4.5 h-4.5 text-emerald-400" />
              <span>Готовность к FACEIT Anti-Cheat</span>
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              Проверка 3 критических требований: Secure Boot (Confirm-SecureBootUEFI), TPM 2.0 (WMI Win32_Tpm) и тип сетевого кабеля.
            </p>
          </div>
          {specs.source !== 'windows_report' && (
            <button
              onClick={onOpenImportModal}
              className="px-3 py-1.5 rounded-lg bg-[#1a202d] hover:bg-[#232b3d] text-amber-400 border border-amber-500/30 text-xs font-semibold flex items-center gap-1.5 cursor-pointer shrink-0"
            >
              <Upload className="w-3.5 h-3.5" />
              <span>Считать Secure Boot &amp; TPM из Windows</span>
            </button>
          )}
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
          {/* Indicator 1: Secure Boot */}
          <div
            className={`p-3.5 rounded-xl border ${
              sbOk
                ? 'bg-emerald-950/20 border-emerald-500/40'
                : 'bg-rose-950/20 border-rose-500/40'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-mono text-slate-400">1. Secure Boot</span>
              {sbOk ? (
                <ShieldCheck className="w-4 h-4 text-emerald-400" />
              ) : (
                <ShieldAlert className="w-4 h-4 text-rose-400" />
              )}
            </div>
            <div className={`text-sm font-bold mt-1 ${sbOk ? 'text-emerald-400' : 'text-rose-400'}`}>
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
                ? 'bg-emerald-950/20 border-emerald-500/40'
                : 'bg-rose-950/20 border-rose-500/40'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-mono text-slate-400">2. TPM 2.0 (fTPM / PTT)</span>
              {tpmOk ? (
                <ShieldCheck className="w-4 h-4 text-emerald-400" />
              ) : (
                <ShieldAlert className="w-4 h-4 text-rose-400" />
              )}
            </div>
            <div className={`text-sm font-bold mt-1 ${tpmOk ? 'text-emerald-400' : 'text-rose-400'}`}>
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
                ? 'bg-emerald-950/20 border-emerald-500/40'
                : 'bg-rose-950/20 border-rose-500/40'
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-mono text-slate-400">3. Тип сети</span>
              {netCableOk ? (
                <Network className="w-4 h-4 text-emerald-400" />
              ) : (
                <Wifi className="w-4 h-4 text-rose-400" />
              )}
            </div>
            <div className={`text-sm font-bold mt-1 ${netCableOk ? 'text-emerald-400' : 'text-rose-400'}`}>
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

      {/* Main Split: Autoexec.cfg Editor + Steam Launch & Boost CS2 */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        {/* Autoexec.cfg Editor with Presets & Pro Crosshairs (7 cols) */}
        <div className="lg:col-span-7 bg-[#12151d] border border-[#1f2533] rounded-xl p-5 flex flex-col justify-between space-y-3">
          <div className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
                <Sliders className="w-4 h-4 text-cyan-400" />
                <span>Редактор autoexec.cfg с пресетами</span>
              </h3>

              <div className="flex flex-wrap items-center gap-1.5">
                <button
                  onClick={() => handleSelectPreset('max_fps')}
                  className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-all cursor-pointer border ${
                    selectedPreset === 'max_fps'
                      ? 'bg-amber-500/20 text-amber-300 border-amber-500/50'
                      : 'bg-[#161a24] text-slate-300 border-[#262e42] hover:bg-[#1e2433]'
                  }`}
                >
                  Макс. FPS
                </button>
                <button
                  onClick={() => handleSelectPreset('faceit_lan')}
                  className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-all cursor-pointer border ${
                    selectedPreset === 'faceit_lan'
                      ? 'bg-emerald-500/20 text-emerald-300 border-emerald-500/50'
                      : 'bg-[#161a24] text-slate-300 border-[#262e42] hover:bg-[#1e2433]'
                  }`}
                >
                  FACEIT / LAN
                </button>
                <button
                  onClick={() => handleSelectPreset('wifi_buffer')}
                  className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-all cursor-pointer border ${
                    selectedPreset === 'wifi_buffer'
                      ? 'bg-sky-500/20 text-sky-300 border-sky-500/50'
                      : 'bg-[#161a24] text-slate-300 border-[#262e42] hover:bg-[#1e2433]'
                  }`}
                >
                  Wi-Fi с буфером тиков
                </button>
              </div>
            </div>

            {/* Pro Crosshairs + viewmodel_fov 68 */}
            <div className="p-2.5 rounded-xl bg-[#0d1017] border border-[#22293a] space-y-2">
              <div className="flex items-center justify-between gap-2 text-[11px] font-mono text-slate-300">
                <span className="flex items-center gap-1.5 font-bold text-amber-300">
                  <Crosshair className="w-3.5 h-3.5" />
                  <span>Прицелы Pro-игроков + viewmodel_fov 68 (вставка в autoexec.cfg):</span>
                </span>
              </div>
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-1.5">
                {PRO_CROSSHAIR_PRESETS.map((pro) => {
                  const active = selectedProCrosshair === pro.key;
                  return (
                    <button
                      key={pro.key}
                      onClick={() => handleInsertProCrosshair(pro.key)}
                      title={pro.role}
                      className={`px-2.5 py-1.5 rounded-lg text-xs font-bold border transition-all cursor-pointer ${
                        active
                          ? 'bg-amber-500/20 text-amber-300 border-amber-500/50'
                          : 'bg-[#151a26] hover:bg-[#1d2536] text-slate-200 border-[#283146]'
                      }`}
                    >
                      {pro.playerName}
                    </button>
                  );
                })}
              </div>
            </div>

            <div>
              <label className="text-[11px] font-mono text-slate-400 flex items-center gap-1.5 mb-1">
                <FolderOpen className="w-3.5 h-3.5 text-slate-400" />
                <span>Целевой путь сохранения в папке CS2 (game\csgo\cfg\):</span>
              </label>
              <input
                type="text"
                value={cfgPath}
                onChange={(e) => setCfgPath(e.target.value)}
                className="w-full px-3 py-1.5 rounded-lg bg-[#090b10] border border-[#232b3d] text-slate-300 font-mono text-[11px] focus:outline-none focus:border-cyan-500/50"
              />
            </div>

            <textarea
              value={editorText}
              onChange={(e) => setEditorText(e.target.value)}
              rows={10}
              spellCheck={false}
              className="w-full p-3 rounded-xl bg-[#090b10] border border-[#232b3d] text-cyan-200 font-mono text-xs leading-relaxed focus:outline-none focus:border-cyan-500/50 resize-y"
            />
          </div>

          <div className="flex flex-col sm:flex-row gap-2">
            <button
              onClick={handleSaveToFolder}
              className="flex-1 py-2.5 px-4 rounded-xl bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-sm"
            >
              {savedSuccess ? <Check className="w-4 h-4" /> : <Download className="w-4 h-4" />}
              <span>
                {savedSuccess
                  ? 'Сохранено! autoexec.cfg скачан'
                  : 'Сохранить autoexec.cfg (game\\csgo\\cfg\\)'}
              </span>
            </button>

            <button
              onClick={handleExportProfileJson}
              className="px-3 py-2.5 rounded-xl bg-[#162032] hover:bg-[#1f2c44] text-sky-300 border border-sky-500/30 text-xs font-bold flex items-center justify-center gap-1.5 cursor-pointer whitespace-nowrap"
              title="Экспорт профиля (autoexec.cfg + параметры запуска) в .json"
            >
              <FileJson className="w-3.5 h-3.5" />
              <span>Экспорт .json</span>
            </button>

            <button
              onClick={() => importFileRef.current?.click()}
              className="px-3 py-2.5 rounded-xl bg-[#191d2b] hover:bg-[#232a3d] text-slate-200 border border-[#2e3850] text-xs font-bold flex items-center justify-center gap-1.5 cursor-pointer whitespace-nowrap"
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

        {/* Safe Steam Launch Constructor & Direct Boost CS2 (5 cols) */}
        <div className="lg:col-span-5 flex flex-col justify-between gap-4">
          <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 space-y-3">
            <div>
              <h3 className="text-sm font-bold text-slate-100">
                Безопасные параметры запуска Steam (Source 2)
              </h3>
              <p className="text-[11px] text-slate-400 mt-0.5">
                Только проверенные флаги CS2 — без устаревших <code className="text-rose-300 font-mono">-high</code> и <code className="text-rose-300 font-mono">-threads</code>, вызывающих статтеры.
              </p>
            </div>

            <div className="space-y-2 text-xs">
              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={optConsole}
                  onChange={(e) => setOptConsole(e.target.checked)}
                  className="rounded accent-emerald-500"
                />
                <span><code className="text-emerald-300 font-mono">-console</code> — консоль разработчика CS2</span>
              </label>

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={optNojoy}
                  onChange={(e) => setOptNojoy(e.target.checked)}
                  className="rounded accent-emerald-500"
                />
                <span><code className="text-emerald-300 font-mono">-nojoy</code> — отключить поддержку джойстиков</span>
              </label>

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-200">
                <input
                  type="checkbox"
                  checked={optExecAutoexec}
                  onChange={(e) => setOptExecAutoexec(e.target.checked)}
                  className="rounded accent-emerald-500"
                />
                <span><code className="text-emerald-300 font-mono">+exec autoexec.cfg</code> — автозагрузка конфига</span>
              </label>

              <div className="pt-1">
                <label className="text-[11px] font-mono text-slate-400 block mb-1">
                  Опциональный лимит +fps_max:
                </label>
                <select
                  value={launchFpsMax}
                  onChange={(e) => setLaunchFpsMax(Number(e.target.value))}
                  className="w-full bg-[#090b10] border border-[#232b3d] text-slate-200 rounded-lg px-2.5 py-1.5 text-xs font-mono focus:outline-none focus:border-emerald-500"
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

            <div className="p-2.5 rounded-lg bg-[#090b10] border border-[#232b3d] font-mono text-xs text-emerald-300 break-all">
              {launchString || '(параметры не выбраны)'}
            </div>

            <button
              onClick={handleCopyLaunch}
              className="w-full py-2 px-3 rounded-lg bg-[#162235] hover:bg-[#1d2d47] text-sky-300 border border-sky-500/30 text-xs font-bold flex items-center justify-center gap-1.5 transition-all cursor-pointer"
            >
              {copiedLaunch ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
              <span>{copiedLaunch ? 'Скопировано в буфер!' : 'Копировать параметры запуска Steam'}</span>
            </button>
          </div>

          {/* Direct Boost CS2 Card */}
          <div className="bg-[#12151d] border border-amber-500/40 rounded-xl p-5 space-y-3">
            <div>
              <h3 className="text-sm font-bold text-amber-400">
                Видеокарта High Performance, FSO Off и AMD ULPS Off
              </h3>
              <p className="text-xs text-slate-400 mt-1 leading-relaxed">
                Привязывает <code className="text-slate-200 font-mono">cs2.exe</code> к дискретной GPU (<code className="text-amber-300 font-mono">GpuPreference=2;</code>), отключает полноэкранную оптимизацию (FSO Off) и отключает AMD ULPS (<code className="text-amber-300 font-mono">EnableUlps=0</code>) для устранения просадок частоты GPU.
              </p>
            </div>

            <button
              onClick={onBoostCs2}
              className={`w-full py-3 px-4 rounded-xl font-bold text-sm flex items-center justify-center gap-2 transition-all cursor-pointer ${
                cs2Boosted
                  ? 'bg-emerald-500 text-slate-950'
                  : 'bg-amber-500 hover:bg-amber-400 text-slate-950 shadow-sm'
              }`}
            >
              {cs2Boosted ? <Check className="w-4 h-4" /> : <Rocket className="w-4 h-4" />}
              <span>{cs2Boosted ? 'CS2 забустен (GPU High + FSO Off + ULPS Off)' : 'Забустить CS2'}</span>
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};
