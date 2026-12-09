import React, { useState, useMemo, useEffect } from 'react';
import { X, Copy, Check, Download, Sliders, ShieldCheck } from 'lucide-react';
import { HardwareSpecs, NetworkHealth } from '../types';
import { buildCs2AutoexecConfig, Cs2AutoexecOptions } from '../data/optimizationScript';

interface Cs2ConfigModalProps {
  isOpen: boolean;
  onClose: () => void;
  specs: HardwareSpecs;
  network: NetworkHealth;
  onSaveAutoexecText?: (cfgText: string) => void;
}

export const Cs2ConfigModal: React.FC<Cs2ConfigModalProps> = ({
  isOpen,
  onClose,
  specs,
  network,
  onSaveAutoexecText,
}) => {
  const recommendedNetBuffer =
    specs.networkType === 'Wi-Fi' || network.jitter > 4.5 || network.packetLossPercent > 0 ? 1 : 0;
  const recommendedRate =
    specs.networkType === 'Wi-Fi' || network.jitter > 6 ? 786432 : 1000000;

  const [opts, setOpts] = useState<Cs2AutoexecOptions>({
    fpsMax: 0,
    fpsMaxUi: 120,
    rate: recommendedRate,
    netBufferTicks: recommendedNetBuffer,
    lowLatencyTick: true,
    playerContrast: true,
    headphoneEq: 1,
    showTelemetryHud: true,
    skipIntro: true,
    measuredHz: specs.refreshRateHz,
  });

  const [copiedLaunch, setCopiedLaunch] = useState(false);
  const [copiedCfg, setCopiedCfg] = useState(false);

  useEffect(() => {
    setOpts((prev) => ({
      ...prev,
      rate: recommendedRate,
      netBufferTicks: recommendedNetBuffer,
      measuredHz: specs.refreshRateHz,
    }));
  }, [recommendedRate, recommendedNetBuffer, specs.refreshRateHz]);

  const { cfgContent, launchOptions } = useMemo(() => buildCs2AutoexecConfig(opts), [opts]);

  useEffect(() => {
    if (onSaveAutoexecText) {
      onSaveAutoexecText(cfgContent);
    }
  }, [cfgContent, onSaveAutoexecText]);

  if (!isOpen) return null;

  const handleCopyLaunch = () => {
    navigator.clipboard.writeText(launchOptions);
    setCopiedLaunch(true);
    setTimeout(() => setCopiedLaunch(false), 1800);
  };

  const handleCopyCfg = () => {
    navigator.clipboard.writeText(cfgContent);
    setCopiedCfg(true);
    setTimeout(() => setCopiedCfg(false), 1800);
  };

  const handleDownloadCfg = () => {
    const blob = new Blob([cfgContent.replace(/\r?\n/g, '\r\n')], {
      type: 'text/plain;charset=utf-8',
    });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'cs2_compready_autoexec.cfg';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/80 backdrop-blur-xs flex items-center justify-center p-4">
      <div className="bg-[#0e1117] border border-[#252c3d] rounded-2xl w-full max-w-4xl max-h-[90vh] flex flex-col shadow-2xl overflow-hidden">
        {/* Header */}
        <div className="px-5 py-3.5 bg-[#131722] border-b border-[#212737] flex items-center justify-between gap-3">
          <div className="flex items-center gap-2.5 min-w-0">
            <div className="w-8 h-8 rounded-xl bg-amber-500/15 border border-amber-500/30 flex items-center justify-center shrink-0">
              <Sliders className="w-4 h-4 text-amber-400" />
            </div>
            <div className="min-w-0">
              <span className="text-xs font-bold text-slate-100 font-mono block truncate">
                Генератор конфига CS2 (autoexec.cfg + Steam Launch)
              </span>
              <span className="text-[10px] text-slate-400 block truncate">
                Автоподбор Sub-Tick буфера и лимитов FPS под ваш пинг ({network.avgPing || '--'} ms) и экран ({specs.refreshRateHz || '--'} Hz)
              </span>
            </div>
          </div>

          <button
            onClick={onClose}
            className="text-slate-400 hover:text-white p-1.5 rounded-lg hover:bg-[#1f2535] transition-colors cursor-pointer shrink-0"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Body */}
        <div className="flex-1 overflow-y-auto grid grid-cols-1 lg:grid-cols-12 divide-y lg:divide-y-0 lg:divide-x divide-[#1e2330]">
          {/* Left Controls */}
          <div className="lg:col-span-5 p-4 space-y-3.5 text-xs">
            <div>
              <label className="text-[11px] font-bold text-slate-300 font-mono block mb-1.5">
                Буфер пакетов Sub-Tick (cl_net_buffer_ticks)
              </label>
              <div className="grid grid-cols-2 gap-2">
                <button
                  onClick={() => setOpts((p) => ({ ...p, netBufferTicks: 0 }))}
                  className={`p-2 rounded-lg border text-left transition-colors cursor-pointer ${
                    opts.netBufferTicks === 0
                      ? 'bg-amber-500/15 border-amber-500/40 text-amber-200'
                      : 'bg-[#141824] border-[#212737] text-slate-400'
                  }`}
                >
                  <span className="font-mono font-bold block">0 тиков</span>
                  <span className="text-[10px] opacity-80">Чистый Ethernet (мин. задержка)</span>
                </button>
                <button
                  onClick={() => setOpts((p) => ({ ...p, netBufferTicks: 1 }))}
                  className={`p-2 rounded-lg border text-left transition-colors cursor-pointer ${
                    opts.netBufferTicks === 1
                      ? 'bg-amber-500/15 border-amber-500/40 text-amber-200'
                      : 'bg-[#141824] border-[#212737] text-slate-400'
                  }`}
                >
                  <span className="font-mono font-bold block">1 тик</span>
                  <span className="text-[10px] opacity-80">Если Wi-Fi или Jitter &gt; 4ms</span>
                </button>
              </div>
            </div>

            <div className="grid grid-cols-2 gap-2">
              <div>
                <label className="text-[11px] font-bold text-slate-300 font-mono block mb-1">
                  Лимит в игре (fps_max)
                </label>
                <select
                  value={opts.fpsMax}
                  onChange={(e) => setOpts((p) => ({ ...p, fpsMax: Number(e.target.value) }))}
                  className="w-full bg-[#141824] border border-[#242c3f] text-slate-200 rounded-lg px-2.5 py-2 text-xs font-mono focus:outline-none focus:border-amber-500"
                >
                  <option value={0}>0 (Без лимита)</option>
                  <option value={300}>300 FPS</option>
                  <option value={400}>400 FPS</option>
                  {specs.refreshRateHz && specs.refreshRateHz >= 60 && (
                    <option value={specs.refreshRateHz * 2}>
                      {specs.refreshRateHz * 2} (2x {specs.refreshRateHz}Hz)
                    </option>
                  )}
                </select>
              </div>

              <div>
                <label className="text-[11px] font-bold text-slate-300 font-mono block mb-1">
                  Ширина канала (rate)
                </label>
                <select
                  value={opts.rate}
                  onChange={(e) => setOpts((p) => ({ ...p, rate: Number(e.target.value) }))}
                  className="w-full bg-[#141824] border border-[#242c3f] text-slate-200 rounded-lg px-2.5 py-2 text-xs font-mono focus:outline-none focus:border-amber-500"
                >
                  <option value={1000000}>1000000 (Макс. оптика)</option>
                  <option value={786432}>786432 (Стандарт)</option>
                  <option value={524288}>524288 (Слабый канал)</option>
                </select>
              </div>
            </div>

            <div className="space-y-2 pt-1">
              <label className="flex items-center justify-between p-2.5 rounded-lg bg-[#141824] border border-[#212737] cursor-pointer">
                <div>
                  <span className="font-semibold text-slate-200 block">Low Latency Client Tick</span>
                  <span className="text-[10px] text-slate-400">Уменьшает инпут-лаг после клиентского тика</span>
                </div>
                <input
                  type="checkbox"
                  checked={opts.lowLatencyTick}
                  onChange={(e) => setOpts((p) => ({ ...p, lowLatencyTick: e.target.checked }))}
                  className="accent-amber-500 w-4 h-4 cursor-pointer"
                />
              </label>

              <label className="flex items-center justify-between p-2.5 rounded-lg bg-[#141824] border border-[#212737] cursor-pointer">
                <div>
                  <span className="font-semibold text-slate-200 block">Повышенный контраст игроков</span>
                  <span className="text-[10px] text-slate-400">r_player_visibility_mode 1</span>
                </div>
                <input
                  type="checkbox"
                  checked={opts.playerContrast}
                  onChange={(e) => setOpts((p) => ({ ...p, playerContrast: e.target.checked }))}
                  className="accent-amber-500 w-4 h-4 cursor-pointer"
                />
              </label>

              <label className="flex items-center justify-between p-2.5 rounded-lg bg-[#141824] border border-[#212737] cursor-pointer">
                <div>
                  <span className="font-semibold text-slate-200 block">Телеметрия кадра и пинга в углу</span>
                  <span className="text-[10px] text-slate-400">Отображает лаги сети и frame-time</span>
                </div>
                <input
                  type="checkbox"
                  checked={opts.showTelemetryHud}
                  onChange={(e) => setOpts((p) => ({ ...p, showTelemetryHud: e.target.checked }))}
                  className="accent-amber-500 w-4 h-4 cursor-pointer"
                />
              </label>
            </div>
          </div>

          {/* Right Preview & Export */}
          <div className="lg:col-span-7 p-4 bg-[#0a0c10] flex flex-col justify-between space-y-3">
            <div className="space-y-3">
              <div>
                <div className="flex items-center justify-between mb-1">
                  <span className="text-[10px] font-bold text-slate-400 uppercase font-mono">
                    Параметры запуска в Steam (Свойства CS2)
                  </span>
                  <button
                    onClick={handleCopyLaunch}
                    className="flex items-center gap-1 text-[10px] text-amber-400 hover:underline cursor-pointer font-mono"
                  >
                    {copiedLaunch ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
                    <span>{copiedLaunch ? 'Скопировано' : 'Копировать'}</span>
                  </button>
                </div>
                <code className="block p-2.5 rounded-lg bg-[#111520] border border-[#202737] text-emerald-400 font-mono text-xs break-all">
                  {launchOptions}
                </code>
              </div>

              <div>
                <div className="flex items-center justify-between mb-1">
                  <span className="text-[10px] font-bold text-slate-400 uppercase font-mono">
                    cs2_compready_autoexec.cfg
                  </span>
                  <button
                    onClick={handleCopyCfg}
                    className="flex items-center gap-1 text-[10px] text-slate-300 hover:text-white cursor-pointer font-mono"
                  >
                    {copiedCfg ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
                    <span>{copiedCfg ? 'Скопировано' : 'Копировать текст'}</span>
                  </button>
                </div>
                <pre className="p-3 rounded-lg bg-[#07090d] border border-[#1a202c] text-slate-200 font-mono text-[11px] leading-relaxed overflow-auto max-h-64">
                  {cfgContent}
                </pre>
              </div>
            </div>

            <div className="flex flex-col sm:flex-row items-center justify-between gap-2 pt-2 border-t border-[#1a202c]">
              <span className="text-[10px] text-slate-400 flex items-center gap-1.5">
                <ShieldCheck className="w-3.5 h-3.5 text-emerald-400 shrink-0" />
                <span>Также включен в установщик CS2CompReady_Setup.cmd (пункт [5])</span>
              </span>
              <button
                onClick={handleDownloadCfg}
                className="w-full sm:w-auto px-4 py-2 bg-amber-500 hover:bg-amber-400 text-slate-950 rounded-lg text-xs font-bold flex items-center justify-center gap-1.5 transition-colors cursor-pointer shrink-0"
              >
                <Download className="w-3.5 h-3.5" />
                <span>Скачать .CFG</span>
              </button>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};
