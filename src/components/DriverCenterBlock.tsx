import React, { useState } from 'react';
import {
  CheckCircle2,
  AlertCircle,
  RefreshCw,
  ChevronDown,
  ChevronUp,
  Upload,
  Keyboard,
  Mouse,
  Monitor,
  Headphones,
  Wifi,
  Cpu,
  Gamepad2,
  Terminal,
  Copy,
  Check,
  ExternalLink,
  AlertTriangle,
} from 'lucide-react';
import { DriverCenterState, HardwareSpecs } from '../types';
import { buildWingetUpgradeCheckPowerShell } from '../data/optimizationScript';
import { copyToClipboard } from '../utils/clipboard';

function getDeviceIcon(name: string) {
  const n = name.toLowerCase();
  if (n.includes('keyboard') || n.includes('клав')) return <Keyboard className="w-3.5 h-3.5 text-[#3B82F6] shrink-0" />;
  if (n.includes('mouse') || n.includes('мыш')) return <Mouse className="w-3.5 h-3.5 text-[#10B981] shrink-0" />;
  if (n.includes('monitor') || n.includes('монит') || (n.includes('display') && !n.includes('nvidia') && !n.includes('radeon') && !n.includes('intel')))
    return <Monitor className="w-3.5 h-3.5 text-violet-400 shrink-0" />;
  if (n.includes('nvidia') || n.includes('radeon') || n.includes('geforce') || n.includes('graphics') || n.includes('gpu'))
    return <Gamepad2 className="w-3.5 h-3.5 text-[#3B82F6] shrink-0" />;
  if (n.includes('audio') || n.includes('sound') || n.includes('realtek') || n.includes('head'))
    return <Headphones className="w-3.5 h-3.5 text-pink-400 shrink-0" />;
  if (n.includes('wi-fi') || n.includes('wifi') || n.includes('wireless') || n.includes('ethernet') || n.includes('lan'))
    return <Wifi className="w-3.5 h-3.5 text-cyan-400 shrink-0" />;
  return <Cpu className="w-3.5 h-3.5 text-slate-400 shrink-0" />;
}

const KNOWN_GAMING_UTILITIES = [
  { id: 'nvidia', brand: 'NVIDIA', name: 'NVIDIA App / GeForce', winget: 'Nvidia.NVIDIAApp', url: 'https://www.nvidia.com/Download/index.aspx' },
  { id: 'logitech', brand: 'Logitech (046D)', name: 'G HUB / Onboard Memory Manager', winget: 'Logitech.GHUB', url: 'https://www.logitechg.com/en-us/innovation/g-hub.html' },
  { id: 'razer', brand: 'Razer (1532)', name: 'Razer Synapse', winget: 'RazerInc.RazerInstaller', url: 'https://www.razer.com/synapse-4' },
  { id: 'steelseries', brand: 'SteelSeries (1038)', name: 'SteelSeries GG / Sonar', winget: 'SteelSeries.GG', url: 'https://steelseries.com/gg' },
  { id: 'hyperx', brand: 'HyperX (0951/03F0)', name: 'HyperX NGENUITY', winget: '', url: 'https://hyperx.com/pages/ngenuity' },
  { id: 'lamzu', brand: 'Lamzu (3554)', name: 'Lamzu Aurora / Firmware', winget: '', url: 'https://lamzu.com/pages/download' },
];

interface DriverCenterBlockProps {
  specs: HardwareSpecs;
  driverState: DriverCenterState;
  hasWindowsReport: boolean;
  onOpenImportModal: () => void;
  onOpenScriptExport: () => void;
  onLog?: (msg: string) => void;
}

export const DriverCenterBlock: React.FC<DriverCenterBlockProps> = ({
  specs,
  driverState,
  hasWindowsReport,
  onOpenImportModal,
  onOpenScriptExport,
  onLog,
}) => {
  const [showDetails, setShowDetails] = useState(false);
  const [selectedUtilityIds, setSelectedUtilityIds] = useState<string[]>(['nvidia', 'logitech']);
  const [copiedWinget, setCopiedWinget] = useState(false);
  const [confirmBatchOpen, setConfirmBatchOpen] = useState(false);

  const pendingUpdates = driverState.items.filter((item) => !item.isUpToDate);
  const usbPeripherals = specs.detectedUsbPeripherals || [];

  const handleCopyWinget = () => {
    void copyToClipboard(buildWingetUpgradeCheckPowerShell());
    setCopiedWinget(true);
    onLog?.('[Центр девайсов] Скопирована команда поиска обновлений ПО: winget upgrade --include-unknown');
    setTimeout(() => setCopiedWinget(false), 1800);
  };

  const toggleUtility = (id: string) => {
    setSelectedUtilityIds((prev) =>
      prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]
    );
  };

  const buildBatchCommand = () => {
    const chosen = KNOWN_GAMING_UTILITIES.filter(
      (u) => selectedUtilityIds.includes(u.id) && u.winget
    );
    if (chosen.length === 0) return 'winget upgrade --include-unknown --accept-source-agreements';
    return chosen
      .map((u) => `winget install --id ${u.winget} -e --accept-package-agreements --accept-source-agreements`)
      .join(' ; ');
  };

  return (
    <div className="glass-panel rounded-2xl p-4 space-y-3">
      <div className="flex flex-col md:flex-row md:items-center justify-between gap-3">
        <div className="flex items-center gap-3 shrink-0 min-w-0">
          {!hasWindowsReport ? (
            <div className="w-7 h-7 rounded-lg bg-[#0B0F19]/80 border border-white/10 flex items-center justify-center shrink-0">
              <AlertCircle className="w-4 h-4 text-[#3B82F6]" />
            </div>
          ) : pendingUpdates.length > 0 ? (
            <div className="w-7 h-7 rounded-lg bg-amber-500/15 border border-amber-500/35 flex items-center justify-center shrink-0">
              <AlertCircle className="w-4 h-4 text-amber-400" />
            </div>
          ) : (
            <div className="w-7 h-7 rounded-lg bg-[#10B981]/15 border border-[#10B981]/35 flex items-center justify-center shrink-0">
              <CheckCircle2 className="w-4 h-4 text-[#10B981]" />
            </div>
          )}

          <div className="min-w-0">
            <div className="flex items-center gap-2 flex-wrap">
              <span className="text-[11px] font-bold text-slate-200 uppercase tracking-wider font-mono">
                Центр девайсов (USB VID), утилит и обновлений (winget)
              </span>
              <span className="text-[10px] text-[#3B82F6] font-mono">
                WMI PnP VID &amp; Microsoft.Update.Session
              </span>
            </div>

            <div className="text-xs text-slate-400 flex items-center gap-1.5 mt-0.5 truncate">
              {!hasWindowsReport ? (
                <span>
                  WMI-отчёт не загружен — распознавание VID мышей/гарнитур и поиск обновлений winget работают в .EXE или после импорта WMI.
                </span>
              ) : pendingUpdates.length > 0 ? (
                <span>
                  Ожидают WHQL:{' '}
                  <strong className="text-amber-300 font-normal">
                    {pendingUpdates.map((i) => i.name).join(', ')}
                  </strong>
                </span>
              ) : (
                <span className="text-[#10B981] flex items-center gap-1">
                  <span>Драйверы актуальны · Найдено USB-девайсов по VID: {usbPeripherals.length}</span>
                </span>
              )}
            </div>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2 ml-auto shrink-0">
          <button
            onClick={handleCopyWinget}
            data-htip="drv_copy_winget"
            className="px-2.5 py-1.5 rounded-lg bg-[#0B0F19]/80 hover:bg-[#2563EB]/20 text-[#60A5FA] border border-white/10 text-[11px] font-mono flex items-center gap-1 cursor-pointer"
          >
            {copiedWinget ? <Check className="w-3.5 h-3.5 text-[#10B981]" /> : <Terminal className="w-3.5 h-3.5" />}
            <span>{copiedWinget ? 'Скопировано' : 'winget upgrade'}</span>
          </button>

          {!hasWindowsReport ? (
            <button
              onClick={onOpenImportModal}
              data-htip="drv_scan_wmi"
              className="bg-[#0B0F19]/80 hover:bg-white/10 text-slate-200 text-xs font-semibold px-3 py-1.5 rounded-lg border border-white/10 transition-colors flex items-center gap-1.5 cursor-pointer whitespace-nowrap"
            >
              <Upload className="w-3.5 h-3.5 text-[#2563EB]" />
              <span>Скан VID и драйверов</span>
            </button>
          ) : pendingUpdates.length > 0 ? (
            <button
              onClick={onOpenScriptExport}
              data-htip="drv_update_whql"
              className="bg-[#10B981] hover:bg-emerald-400 text-slate-950 text-xs font-bold px-3 py-1.5 rounded-lg shadow-sm transition-all flex items-center gap-1.5 cursor-pointer whitespace-nowrap"
            >
              <RefreshCw className="w-3.5 h-3.5" />
              <span>Обновить WHQL</span>
            </button>
          ) : null}

          <button
            onClick={() => setShowDetails(!showDetails)}
            data-htip="drv_toggle_details"
            className="text-[11px] text-white flex items-center gap-1 px-2.5 py-1.5 rounded-lg bg-[#2563EB]/25 hover:bg-[#2563EB]/40 border border-[#2563EB]/40 transition-colors cursor-pointer whitespace-nowrap"
          >
            {showDetails ? <ChevronUp className="w-3.5 h-3.5" /> : <ChevronDown className="w-3.5 h-3.5" />}
            <span>{showDetails ? 'Свернуть центр' : 'Девайсы и утилиты'}</span>
          </button>
        </div>
      </div>

      {showDetails && (
        <div className="pt-3 border-t border-white/10 space-y-3 text-[11px]">
          {usbPeripherals.length > 0 && (
            <div className="space-y-1.5">
              <span className="text-[10.5px] font-mono uppercase text-[#10B981] font-bold block">
                Обнаруженные игровые девайсы по USB VID:
              </span>
              <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-2">
                {usbPeripherals.map((dev, idx) => (
                  <div
                    key={`${dev.vid}-${idx}`}
                    className="glass-subpanel p-2.5 rounded-lg flex items-center justify-between gap-2"
                  >
                    <div className="min-w-0">
                      <div className="font-semibold text-slate-200 truncate">
                        {dev.deviceName}
                      </div>
                      <div className="text-[10px] font-mono text-slate-400">
                        {dev.brand} · {dev.vid} · {dev.officialUtility}
                      </div>
                    </div>
                    {dev.url && (
                      <a
                        href={dev.url}
                        target="_blank"
                        rel="noopener noreferrer"
                        data-htip-title={`Официальный сайт ${dev.brand}`}
                        data-htip-desc="Открывает официальную страницу производителя этого устройства, чтобы скачать свежую прошивку или фирменную программу настройки."
                        className="text-[#3B82F6] hover:text-blue-300 shrink-0"
                      >
                        <ExternalLink className="w-3.5 h-3.5" />
                      </a>
                    )}
                  </div>
                ))}
              </div>
            </div>
          )}

          {driverState.items.length > 0 && (
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-2">
              {driverState.items.map((item) => (
                <div
                  key={item.id}
                  className="glass-subpanel p-2.5 rounded-lg flex flex-col justify-between"
                >
                  <div className="flex items-center justify-between gap-2">
                    <div className="flex items-center gap-1.5 min-w-0">
                      {getDeviceIcon(item.name)}
                      <span className="font-semibold text-slate-200 truncate">
                        {item.name}
                      </span>
                    </div>
                    {item.isUpToDate ? (
                      <span className="text-[10px] text-[#10B981] font-mono shrink-0">WHQL OK</span>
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

          <div className="space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-[10.5px] font-mono uppercase text-[#3B82F6] font-bold">
                Официальные утилиты периферии и GPU (winget / официальные сайты):
              </span>
              <span className="text-[10px] text-slate-400 font-mono">
                В .EXE пользовательские утилиты сохраняются в C:\CS2CompReady\custom_tools.json
              </span>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-2">
              {KNOWN_GAMING_UTILITIES.map((util) => {
                const checked = selectedUtilityIds.includes(util.id);
                return (
                  <label
                    key={util.id}
                    data-htip="drv_util_checkbox"
                    className={`p-2.5 rounded-lg border flex items-center justify-between gap-2 cursor-pointer transition-colors ${
                      checked
                        ? 'bg-[#2563EB]/15 border-[#2563EB]/50'
                        : 'glass-subpanel'
                    }`}
                  >
                    <div className="flex items-center gap-2 min-w-0">
                      <input
                        type="checkbox"
                        checked={checked}
                        onChange={() => toggleUtility(util.id)}
                        className="rounded accent-[#2563EB] shrink-0"
                      />
                      <div className="min-w-0">
                        <div className="font-semibold text-slate-200 truncate">{util.name}</div>
                        <div className="text-[10px] text-slate-400 font-mono truncate">
                          {util.brand} {util.winget ? `· ${util.winget}` : '· Офиц. страница'}
                        </div>
                      </div>
                    </div>
                    <a
                      href={util.url}
                      target="_blank"
                      rel="noopener noreferrer"
                      data-htip-title={`Скачать ${util.name}`}
                      data-htip-desc="Открывает официальный сайт производителя этой программы без посредников."
                      onClick={(e) => e.stopPropagation()}
                      className="text-[#3B82F6] hover:text-blue-300 shrink-0"
                    >
                      <ExternalLink className="w-3.5 h-3.5" />
                    </a>
                  </label>
                );
              })}
            </div>

            {!confirmBatchOpen ? (
              <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
                <span className="text-[10.5px] text-amber-300/90 flex items-center gap-1">
                  <AlertTriangle className="w-3.5 h-3.5 shrink-0" />
                  <span>Перед установкой драйверов и утилит рекомендуется закрыть cs2.exe.</span>
                </span>
                <button
                  onClick={() => setConfirmBatchOpen(true)}
                  data-htip="drv_batch_btn"
                  className="px-3 py-1.5 rounded-lg bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-bold text-xs cursor-pointer"
                >
                  Подготовить пакетную установку (winget)
                </button>
              </div>
            ) : (
              <div className="p-3 rounded-lg glass-subpanel border border-[#2563EB]/40 space-y-2">
                <div className="text-xs font-bold text-[#60A5FA]">
                  Подтвердите команду пакетной установки (убедитесь, что cs2.exe закрыт):
                </div>
                <code className="block p-2 rounded bg-[#070A12] text-[#10B981] font-mono text-[10.5px] break-all">
                  {buildBatchCommand()}
                </code>
                <div className="flex items-center gap-2">
                  <button
                    onClick={() => {
                      void copyToClipboard(buildBatchCommand());
                      onLog?.('[Центр девайсов] Команда пакетной установки winget подтверждена и скопирована в буфер обмена.');
                      setConfirmBatchOpen(false);
                    }}
                    className="px-3 py-1.5 rounded bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-bold text-xs flex items-center gap-1 cursor-pointer"
                  >
                    <Copy className="w-3.5 h-3.5" />
                    <span>Подтвердить и скопировать команду</span>
                  </button>
                  <button
                    onClick={() => setConfirmBatchOpen(false)}
                    className="px-3 py-1.5 rounded bg-white/10 text-slate-300 text-xs cursor-pointer"
                  >
                    Отмена
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
};
