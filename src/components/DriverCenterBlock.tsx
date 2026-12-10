import React, { useState } from 'react';
import { CheckCircle2, AlertCircle, RefreshCw, ChevronDown, ChevronUp, Upload, Keyboard, Mouse, Monitor, Headphones, Wifi, Cpu, Gamepad2 } from 'lucide-react';
import { DriverCenterState } from '../types';

function getDeviceIcon(name: string) {
  const n = name.toLowerCase();
  if (n.includes('keyboard') || n.includes('клав')) return <Keyboard className="w-3.5 h-3.5 text-sky-400 shrink-0" />;
  if (n.includes('mouse') || n.includes('мыш')) return <Mouse className="w-3.5 h-3.5 text-emerald-400 shrink-0" />;
  if (n.includes('monitor') || n.includes('монит') || n.includes('display') && !n.includes('nvidia') && !n.includes('radeon') && !n.includes('intel'))
    return <Monitor className="w-3.5 h-3.5 text-violet-400 shrink-0" />;
  if (n.includes('nvidia') || n.includes('radeon') || n.includes('geforce') || n.includes('graphics') || n.includes('gpu'))
    return <Gamepad2 className="w-3.5 h-3.5 text-amber-400 shrink-0" />;
  if (n.includes('audio') || n.includes('sound') || n.includes('realtek') || n.includes('head'))
    return <Headphones className="w-3.5 h-3.5 text-pink-400 shrink-0" />;
  if (n.includes('wi-fi') || n.includes('wifi') || n.includes('wireless') || n.includes('ethernet') || n.includes('lan'))
    return <Wifi className="w-3.5 h-3.5 text-cyan-400 shrink-0" />;
  return <Cpu className="w-3.5 h-3.5 text-slate-400 shrink-0" />;
}

interface DriverCenterBlockProps {
  driverState: DriverCenterState;
  hasWindowsReport: boolean;
  onOpenImportModal: () => void;
  onOpenScriptExport: () => void;
}

export const DriverCenterBlock: React.FC<DriverCenterBlockProps> = ({
  driverState,
  hasWindowsReport,
  onOpenImportModal,
  onOpenScriptExport,
}) => {
  const [showDetails, setShowDetails] = useState(false);

  const pendingUpdates = driverState.items.filter((item) => !item.isUpToDate);

  return (
    <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-3.5 shadow-lg">
      <div className="flex flex-col md:flex-row md:items-center justify-between gap-3">
        {/* Left: Icon & Status */}
        <div className="flex items-center gap-3 shrink-0 min-w-0">
          {!hasWindowsReport ? (
            <div className="w-7 h-7 rounded-lg bg-slate-800 border border-slate-700 flex items-center justify-center shrink-0">
              <AlertCircle className="w-4 h-4 text-amber-400" />
            </div>
          ) : pendingUpdates.length > 0 ? (
            <div className="w-7 h-7 rounded-lg bg-amber-500/10 border border-amber-500/30 flex items-center justify-center shrink-0">
              <AlertCircle className="w-4 h-4 text-amber-400" />
            </div>
          ) : (
            <div className="w-7 h-7 rounded-lg bg-emerald-500/10 border border-emerald-500/30 flex items-center justify-center shrink-0">
              <CheckCircle2 className="w-4 h-4 text-emerald-400" />
            </div>
          )}

          <div className="min-w-0">
            <div className="flex items-center gap-2">
              <span className="text-[11px] font-bold text-slate-300 uppercase tracking-wider font-mono">
                2. Умный центр драйверов
              </span>
              <span className="text-[10px] text-slate-400 font-mono">
                Microsoft.Update.Session &amp; WMI GPU
              </span>
            </div>

            <div className="text-xs text-slate-400 flex items-center gap-1.5 mt-0.5 truncate">
              {!hasWindowsReport ? (
                <span>
                  Браузер не имеет доступа к реестру драйверов Windows — запустите WMI-сканер или .exe на ПК.
                </span>
              ) : pendingUpdates.length > 0 ? (
                <span>
                  Ожидают установки WHQL:{' '}
                  <strong className="text-amber-300 font-normal">
                    {pendingUpdates.map((i) => i.name).join(', ')}
                  </strong>
                </span>
              ) : (
                <span className="text-emerald-400/90 flex items-center gap-1">
                  <span>Драйверы в порядке</span>
                  {driverState.items[0] && (
                    <span className="text-slate-400 text-[11px]">
                      · {driverState.items[0].name} (v{driverState.items[0].currentVersion}) · WHQL актуален
                    </span>
                  )}
                </span>
              )}
            </div>
          </div>
        </div>

        {/* Right Actions */}
        <div className="flex items-center gap-2 ml-auto shrink-0">
          {!hasWindowsReport ? (
            <button
              onClick={onOpenImportModal}
              className="bg-[#1b2232] hover:bg-[#242e44] text-amber-300 text-xs font-semibold px-3 py-1.5 rounded-lg border border-amber-500/30 transition-colors flex items-center gap-1.5 cursor-pointer whitespace-nowrap"
            >
              <Upload className="w-3.5 h-3.5" />
              <span>Проверить драйверы ПК</span>
            </button>
          ) : pendingUpdates.length > 0 ? (
            <button
              onClick={onOpenScriptExport}
              className="bg-emerald-600 hover:bg-emerald-500 text-white text-xs font-bold px-3.5 py-1.5 rounded-lg shadow-sm transition-all flex items-center gap-1.5 cursor-pointer whitespace-nowrap"
              title="Установка WHQL выполняется нативным скриптом или .exe с правами Администратора"
            >
              <RefreshCw className="w-3.5 h-3.5" />
              <span>Обновить через Windows (.exe / .ps1)</span>
            </button>
          ) : null}

          {driverState.items.length > 0 && (
            <button
              onClick={() => setShowDetails(!showDetails)}
              className="text-[11px] text-sky-300 hover:text-white flex items-center gap-1 px-2.5 py-1 rounded bg-[#162235] hover:bg-[#1e2d45] transition-colors cursor-pointer whitespace-nowrap"
            >
              {showDetails ? <ChevronUp className="w-3.5 h-3.5" /> : <ChevronDown className="w-3.5 h-3.5" />}
              <span>{showDetails ? 'Скрыть список' : `Драйверы (${driverState.items.length})`}</span>
            </button>
          )}
        </div>
      </div>

      {showDetails && driverState.items.length > 0 && (
        <div className="mt-3 pt-3 border-t border-[#1e2330] grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-2 text-[11px]">
          {driverState.items.map((item) => (
            <div
              key={item.id}
              className="bg-[#161a24] p-2.5 rounded-lg border border-[#202737] flex flex-col justify-between"
            >
              <div className="flex items-center justify-between gap-2">
                <div className="flex items-center gap-1.5 min-w-0">
                  {getDeviceIcon(item.name)}
                  <span className="font-semibold text-slate-200 truncate" title={item.name}>
                    {item.name}
                  </span>
                </div>
                {item.isUpToDate ? (
                  <span className="text-[10px] text-emerald-400 font-mono shrink-0">WHQL OK</span>
                ) : (
                  <span className="text-[10px] text-amber-400 font-mono shrink-0">Обновить</span>
                )}
              </div>
              <div className="text-[10px] text-slate-400 mt-1 flex justify-between">
                <span>Версия: {item.currentVersion}</span>
                <span>{item.provider}</span>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
};
