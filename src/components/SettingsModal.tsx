import React from 'react';
import {
  X,
  RefreshCw,
  BookOpen,
  Sparkles,
  Cpu,
  Terminal,
  FileCode2,
  Compass,
  ShieldCheck,
} from 'lucide-react';

interface SettingsModalProps {
  isOpen: boolean;
  onClose: () => void;
  logsCount: number;
  onOpenUpdateModal: () => void;
  onOpenAboutModal: () => void;
  onOpenStartGuideModal: () => void;
  onOpenAIModal: () => void;
  onOpenImportModal: () => void;
  onOpenLogsModal: () => void;
  onOpenScriptModal: () => void;
}

export const SettingsModal: React.FC<SettingsModalProps> = ({
  isOpen,
  onClose,
  logsCount,
  onOpenUpdateModal,
  onOpenAboutModal,
  onOpenStartGuideModal,
  onOpenAIModal,
  onOpenImportModal,
  onOpenLogsModal,
  onOpenScriptModal,
}) => {
  if (!isOpen) return null;

  const items = [
    {
      title: 'Считать WMI / BIOS с ПК',
      desc: 'Импорт реальной конфигурации CPU, GPU, XMP, TPM 2.0 и Secure Boot',
      icon: Cpu,
      accent: 'text-[#2563EB]',
      action: () => {
        onClose();
        onOpenImportModal();
      },
    },
    {
      title: 'ИИ-Анализ и Гид по BIOS',
      desc: 'Персональный разбор узких мест под ваш процессор, память и видеокарту',
      icon: Sparkles,
      accent: 'text-[#10B981]',
      action: () => {
        onClose();
        onOpenAIModal();
      },
    },
    {
      title: 'Обновить программу с GitHub',
      desc: 'Проверка новых сборок CS2CompReady.exe и список изменений',
      icon: RefreshCw,
      accent: 'text-sky-400',
      action: () => {
        onClose();
        onOpenUpdateModal();
      },
    },
    {
      title: `Журнал действий и консоль (${logsCount})`,
      desc: 'Полный лог применённых твиков, бэкапов и замеров',
      icon: Terminal,
      accent: 'text-amber-400',
      action: () => {
        onClose();
        onOpenLogsModal();
      },
    },
    {
      title: 'Экспорт скриптов (.bat / .ps1 / .reg)',
      desc: 'Отдельные автономные скрипты оптимизации и отката restore.reg',
      icon: FileCode2,
      accent: 'text-emerald-400',
      action: () => {
        onClose();
        onOpenScriptModal();
      },
    },
    {
      title: 'Инструкция «С чего начать»',
      desc: 'Пошаговый порядок безопасной настройки и запуска на Windows 10/11',
      icon: Compass,
      accent: 'text-blue-400',
      action: () => {
        onClose();
        onOpenStartGuideModal();
      },
    },
    {
      title: 'Описание и совместимость FACEIT',
      desc: 'Принципы Safe-by-Design и гарантия отсутствия конфликтов с античитом',
      icon: BookOpen,
      accent: 'text-slate-300',
      action: () => {
        onClose();
        onOpenAboutModal();
      },
    },
  ];

  return (
    <div className="fixed inset-0 z-50 bg-black/75 backdrop-blur-md flex items-center justify-center p-4">
      <div className="w-full max-w-lg rounded-2xl bg-[#131B2E]/95 backdrop-blur-xl border border-white/10 shadow-2xl overflow-hidden">
        <div className="px-5 py-4 border-b border-white/10 flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <div className="w-8 h-8 rounded-lg bg-[#2563EB]/20 border border-[#2563EB]/40 flex items-center justify-center text-[#3B82F6]">
              <ShieldCheck className="w-4.5 h-4.5" />
            </div>
            <div>
              <h3 className="text-sm font-bold text-slate-100">Настройки и инструменты BoostLab</h3>
              <p className="text-[11px] text-slate-400">
                CS2 CompReady Engine v1.5 · C:\CS2CompReady
              </p>
            </div>
          </div>
          <button
            onClick={onClose}
            className="w-7 h-7 rounded-lg flex items-center justify-center text-slate-400 hover:text-slate-100 hover:bg-white/10 transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="p-4 space-y-2 max-h-[75vh] overflow-y-auto">
          {items.map((item) => {
            const Icon = item.icon;
            return (
              <button
                key={item.title}
                onClick={item.action}
                className="w-full p-3 rounded-xl bg-[#0B0F19]/65 hover:bg-[#2563EB]/15 border border-white/10 hover:border-[#2563EB]/50 flex items-center gap-3 text-left transition-all cursor-pointer"
              >
                <div className="w-9 h-9 rounded-lg bg-[#131B2E] border border-white/10 flex items-center justify-center shrink-0">
                  <Icon className={`w-4 h-4 ${item.accent}`} />
                </div>
                <div className="min-w-0 flex-1">
                  <div className="text-xs font-bold text-slate-100">{item.title}</div>
                  <div className="text-[11px] text-slate-400 truncate">{item.desc}</div>
                </div>
              </button>
            );
          })}
        </div>
      </div>
    </div>
  );
};
