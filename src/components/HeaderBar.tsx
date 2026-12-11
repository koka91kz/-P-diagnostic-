import React from 'react';
import { Minus, X, Code2, Monitor, Laptop, Download, ShieldCheck, RefreshCw, ClipboardList, BookOpen } from 'lucide-react';

interface HeaderBarProps {
  activeTab: 'app' | 'code' | 'scripts';
  setActiveTab: (tab: 'app' | 'code' | 'scripts') => void;
  onClose: () => void;
  onMinimize: () => void;
  isOptimized: boolean;
  isLaptop?: boolean;
  deviceModeLabel?: string;
  onOpenAIModal: () => void;
  onOpenUpdateModal: () => void;
  onOpenAboutModal: () => void;
}

export const HeaderBar: React.FC<HeaderBarProps> = ({
  activeTab,
  setActiveTab,
  onClose,
  onMinimize,
  isOptimized,
  isLaptop,
  deviceModeLabel,
  onOpenAIModal,
  onOpenUpdateModal,
  onOpenAboutModal,
}) => {
  const modeText = deviceModeLabel || (isLaptop ? 'Режим: Ноутбук' : 'Режим: Стационарный ПК');
  return (
    <header className="min-h-12 bg-[#0c0e14] border-b border-[#1e2330] flex flex-wrap items-center justify-between gap-2 px-4 py-2 select-none shrink-0">
      {/* Brand & Title */}
      <div className="flex items-center gap-2.5 shrink-0">
        <div className="w-7 h-7 rounded-lg bg-[#0d121f] border border-amber-500/70 flex items-center justify-center shadow-xs">
          <svg viewBox="0 0 32 32" className="w-5 h-5" aria-hidden="true">
            <circle cx="16" cy="16" r="10.5" fill="none" stroke="#38bdf8" strokeWidth="1.6" strokeDasharray="5 3" />
            <path d="M17.5 5.5L10.5 17h5l-1.5 9.5L22 14.5h-5z" fill="#fbbf24" />
          </svg>
        </div>
        <div className="flex items-center gap-2">
          <span className="text-slate-100 font-bold text-xs tracking-wider uppercase font-mono whitespace-nowrap">
            CS2 CompReady v1.5
          </span>
          <span
            className={`hidden md:flex text-[10px] font-mono items-center gap-1 px-1.5 py-0.5 rounded border whitespace-nowrap ${
              isLaptop
                ? 'text-sky-300 bg-sky-500/10 border-sky-500/25'
                : 'text-violet-300 bg-violet-500/10 border-violet-500/25'
            }`}
            title="Определяется автоматически через WMI (Win32_SystemEnclosure -> ChassisTypes)"
          >
            {isLaptop ? <Laptop className="w-3 h-3" /> : <Monitor className="w-3 h-3" />}
            <span>{modeText}</span>
          </span>
          <span className="hidden xl:flex text-[10px] text-emerald-400/90 font-mono items-center gap-1 bg-emerald-500/10 px-1.5 py-0.5 rounded border border-emerald-500/20">
            <ShieldCheck className="w-3 h-3" />
            Safe-by-Design
          </span>
          {isOptimized && (
            <span className="text-[10px] text-amber-400 font-mono bg-amber-500/10 px-1.5 py-0.5 rounded border border-amber-500/20 whitespace-nowrap">
              Готов
            </span>
          )}
        </div>
      </div>

      {/* Navigation tabs */}
      <nav className="flex items-center gap-1 bg-[#131722] p-0.5 rounded-lg border border-[#222838] overflow-x-auto max-w-full">
        <button
          onClick={() => setActiveTab('app')}
          className={`flex items-center gap-1.5 px-2.5 py-1 text-xs font-medium rounded-md transition-all whitespace-nowrap cursor-pointer ${
            activeTab === 'app'
              ? 'bg-amber-500/15 text-amber-400 border border-amber-500/30 shadow-xs'
              : 'text-slate-400 hover:text-slate-200'
          }`}
        >
          <Monitor className="w-3.5 h-3.5" />
          <span>Панель</span>
        </button>

        <button
          onClick={() => setActiveTab('code')}
          className={`flex items-center gap-1.5 px-2.5 py-1 text-xs font-medium rounded-md transition-all whitespace-nowrap cursor-pointer ${
            activeTab === 'code'
              ? 'bg-amber-500/15 text-amber-400 border border-amber-500/30 shadow-xs'
              : 'text-slate-400 hover:text-slate-200'
          }`}
        >
          <Code2 className="w-3.5 h-3.5" />
          <span>Сборка .EXE</span>
        </button>

        <button
          onClick={() => setActiveTab('scripts')}
          className={`flex items-center gap-1.5 px-2.5 py-1 text-xs font-medium rounded-md transition-all whitespace-nowrap cursor-pointer ${
            activeTab === 'scripts'
              ? 'bg-emerald-500/15 text-emerald-400 border border-emerald-500/30 shadow-xs'
              : 'text-slate-400 hover:text-slate-200'
          }`}
        >
          <Download className="w-3.5 h-3.5" />
          <span>Скачать для ПК</span>
        </button>
      </nav>

      {/* Update, AI Assistant & Window Controls */}
      <div className="flex items-center gap-1.5 shrink-0">
        <div className="flex items-center">
          <button
            onClick={onOpenUpdateModal}
            className="flex items-center gap-1.5 px-2.5 py-1 text-xs font-semibold rounded-l-md bg-sky-500/15 text-sky-300 border border-sky-500/30 hover:bg-sky-500/25 transition-all cursor-pointer whitespace-nowrap"
            title="Проверить и установить обновление с GitHub"
          >
            <RefreshCw className="w-3 h-3" />
            <span>Обновить</span>
          </button>
          <button
            onClick={onOpenUpdateModal}
            className="flex items-center justify-center px-2 py-1 text-xs font-semibold rounded-r-md bg-amber-500/15 text-amber-300 border border-l-0 border-sky-500/30 hover:bg-amber-500/25 transition-all cursor-pointer"
            title="Что нового в последнем обновлении: дата, время, полный список изменений"
            aria-label="Описание последнего обновления"
          >
            <ClipboardList className="w-3.5 h-3.5" />
          </button>
        </div>

        <button
          onClick={onOpenAboutModal}
          className="flex items-center gap-1.5 px-2.5 py-1 text-xs font-semibold rounded-md bg-blue-500/15 text-blue-300 border border-blue-500/30 hover:bg-blue-500/25 transition-all cursor-pointer whitespace-nowrap"
          title="Полное описание приложения CS2 CompReady и всех функций"
        >
          <BookOpen className="w-3.5 h-3.5" />
          <span>Описание</span>
        </button>

        <button
          onClick={onOpenAIModal}
          className="flex items-center gap-1.5 px-2.5 py-1 text-xs font-semibold rounded-md bg-amber-500/15 text-amber-300 border border-amber-500/30 hover:bg-amber-500/25 transition-all cursor-pointer whitespace-nowrap"
          title="Запустить анализ ПК и BIOS через бесплатного ИИ-агента"
        >
          <span>ИИ-Анализ и BIOS</span>
        </button>

        <button
          onClick={onMinimize}
          className="w-7 h-7 flex items-center justify-center rounded text-slate-400 hover:bg-[#1a1f2c] hover:text-slate-200 transition-colors cursor-pointer"
          title="Свернуть"
        >
          <Minus className="w-3.5 h-3.5" />
        </button>
        <button
          onClick={onClose}
          className="w-7 h-7 flex items-center justify-center rounded text-slate-400 hover:bg-rose-500/20 hover:text-rose-300 transition-colors cursor-pointer"
          title="Закрыть приложение"
        >
          <X className="w-3.5 h-3.5" />
        </button>
      </div>
    </header>
  );
};
