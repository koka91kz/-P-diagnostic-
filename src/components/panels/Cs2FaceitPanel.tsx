import React, { useState, useMemo, useEffect } from 'react';
import { HardwareSpecs, NetworkHealth } from '../../types';
import { AutoexecPresetId, buildCs2AutoexecPreset } from '../../data/optimizationScript';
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

  // Steam Launch Options constructor state
  const [optConsole, setOptConsole] = useState(true);
  const [optNojoy, setOptNojoy] = useState(true);
  const [optExecAutoexec, setOptExecAutoexec] = useState(true);
  const [optHigh, setOptHigh] = useState(true);
  const [optThreads, setOptThreads] = useState(false);

  const [savedSuccess, setSavedSuccess] = useState(false);
  const [copiedLaunch, setCopiedLaunch] = useState(false);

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
    const next = buildCs2AutoexecPreset(preset, {
      cpuCores: specs.cpuCores,
      measuredHz: specs.refreshRateHz,
    }).cfgContent;
    setEditorText(next);
    const label =
      preset === 'max_fps'
        ? 'Макс. FPS'
        : preset === 'faceit_lan'
          ? 'FACEIT / LAN'
          : 'Wi-Fi с буфером тиков';
    onLog(`[autoexec.cfg] Загружен пресет «${label}».`);
  };

  const launchString = useMemo(() => {
    const parts: string[] = [];
    if (optHigh) parts.push('-high');
    if (optThreads) {
      const threads = Math.min(17, Math.max(3, (specs.cpuCores || 4) + 1));
      parts.push(`-threads ${threads}`);
    }
    if (optConsole) parts.push('-console');
    if (optNojoy) parts.push('-nojoy');
    if (optExecAutoexec) parts.push('+exec autoexec.cfg');
    return parts.join(' ');
  }, [optConsole, optNojoy, optExecAutoexec, optHigh, optThreads, specs.cpuCores]);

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
    onLog(`[Steam] Скопированы параметры запуска CS2: ${launchString}`);
    setTimeout(() => setCopiedLaunch(false), 2000);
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
        {/* Autoexec.cfg Editor with Presets (7 cols) */}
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
              rows={11}
              spellCheck={false}
              className="w-full p-3 rounded-xl bg-[#090b10] border border-[#232b3d] text-cyan-200 font-mono text-xs leading-relaxed focus:outline-none focus:border-cyan-500/50 resize-y"
            />
          </div>

          <button
            onClick={handleSaveToFolder}
            className="w-full py-2.5 px-4 rounded-xl bg-emerald-500 hover:bg-emerald-400 text-slate-950 font-bold text-xs flex items-center justify-center gap-2 transition-all cursor-pointer shadow-sm"
          >
            {savedSuccess ? <Check className="w-4 h-4" /> : <Download className="w-4 h-4" />}
            <span>
              {savedSuccess
                ? 'Сохранено! Конфиг autoexec.cfg скачан и встроен в установщик .cmd'
                : 'Сохранить autoexec.cfg для папки game\\csgo\\cfg\\'}
            </span>
          </button>
        </div>

        {/* Steam Launch Constructor & Direct Boost CS2 (5 cols) */}
        <div className="lg:col-span-5 flex flex-col justify-between gap-4">
          <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 space-y-3">
            <h3 className="text-sm font-bold text-slate-100">
              Конструктор параметров запуска Steam
            </h3>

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

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-300">
                <input
                  type="checkbox"
                  checked={optHigh}
                  onChange={(e) => setOptHigh(e.target.checked)}
                  className="rounded accent-amber-500"
                />
                <span><code className="text-amber-300 font-mono">-high</code> — высокий приоритет CPU процесса</span>
              </label>

              <label className="flex items-center gap-2.5 cursor-pointer text-slate-300">
                <input
                  type="checkbox"
                  checked={optThreads}
                  onChange={(e) => setOptThreads(e.target.checked)}
                  className="rounded accent-amber-500"
                />
                <span><code className="text-amber-300 font-mono">-threads</code> — распределение потоков под CPU</span>
              </label>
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
                Привязка видеокарты и экрана для cs2.exe
              </h3>
              <p className="text-xs text-slate-400 mt-1 leading-relaxed">
                Привязывает <code className="text-slate-200 font-mono">cs2.exe</code> к дискретной видеокарте High Performance GPU (<code className="text-amber-300 font-mono">GpuPreference=2;</code>) в реестре Windows и отключает полноэкранную оптимизацию (<code className="text-amber-300 font-mono">DISABLEDXMAXIMIZEDWINDOWEDMODE</code>).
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
              <span>{cs2Boosted ? 'CS2 забустен (GPU High Perf + FSO Off)' : 'Забустить CS2'}</span>
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};
