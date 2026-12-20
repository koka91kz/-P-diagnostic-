import React from 'react';
import { X, Copy, Check, Terminal, ShieldAlert } from 'lucide-react';
import { copyToClipboard } from '../utils/clipboard';

interface ExecutionConsoleModalProps {
  isOpen: boolean;
  onClose: () => void;
  logs: string[];
}

export const ExecutionConsoleModal: React.FC<ExecutionConsoleModalProps> = ({
  isOpen,
  onClose,
  logs,
}) => {
  const [copied, setCopied] = React.useState(false);

  if (!isOpen) return null;

  const handleCopy = () => {
    void copyToClipboard(logs.join('\n'));
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/70 backdrop-blur-xs flex items-center justify-center p-4">
      <div className="bg-[#0e1117] border border-[#232938] rounded-xl w-full max-w-3xl max-h-[85vh] flex flex-col shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150">
        {/* Header */}
        <div className="px-4 py-3 bg-[#131722] border-b border-[#212737] flex items-center justify-between">
          <div className="flex items-center gap-2">
            <Terminal className="w-4 h-4 text-amber-400" />
            <span className="text-xs font-bold text-slate-200 font-mono">
              Windows System &amp; Network Engineer — Консоль выполнения
            </span>
          </div>

          <div className="flex items-center gap-2">
            <button
              onClick={handleCopy}
              className="flex items-center gap-1 text-xs text-slate-300 hover:text-white bg-[#1c2231] px-2.5 py-1 rounded border border-[#2b3449] transition-colors"
            >
              {copied ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
              <span>{copied ? 'Скопировано' : 'Копировать логи'}</span>
            </button>
            <button
              onClick={onClose}
              className="text-slate-400 hover:text-white p-1 rounded hover:bg-[#1f2535] transition-colors"
            >
              <X className="w-4 h-4" />
            </button>
          </div>
        </div>

        {/* Console Body */}
        <div className="p-4 bg-[#0a0c10] overflow-y-auto flex-1 font-mono text-xs text-slate-300 space-y-1 selection:bg-amber-500/30">
          <div className="text-[11px] text-slate-500 pb-2 border-b border-[#1b202c] mb-2 flex items-center justify-between">
            <span>PowerShell 7 / CMD Environment Elevation (Admin Mode)</span>
            <span>Target: Windows 10/11 x64</span>
          </div>

          {logs.length === 0 ? (
            <div className="text-slate-500 italic py-8 text-center">
              Очередь выполнения пуста. Нажмите «Повысить стабильность FPS» для старта.
            </div>
          ) : (
            logs.map((log, idx) => {
              const isError = log.includes('ERR') || log.includes('Warning');
              const isSuccess = log.includes('SUCCESS') || log.includes('OK') || log.includes('✓');
              const isHeader = log.startsWith('===') || log.startsWith('[CS2');

              return (
                <div
                  key={idx}
                  className={`leading-relaxed ${
                    isError
                      ? 'text-rose-400'
                      : isSuccess
                        ? 'text-emerald-400 font-medium'
                        : isHeader
                          ? 'text-amber-400 font-bold pt-1'
                          : 'text-slate-300'
                  }`}
                >
                  {log}
                </div>
              );
            })
          )}
        </div>

        {/* Footer info */}
        <div className="px-4 py-2.5 bg-[#12151e] border-t border-[#1f2535] text-[11px] text-slate-400 flex items-center justify-between">
          <div className="flex items-center gap-1.5">
            <ShieldAlert className="w-3.5 h-3.5 text-emerald-400" />
            <span>Все операции производятся через стандартные Win32 API и не нарушают античит VAC.</span>
          </div>
          <span className="font-mono text-slate-500">Exit Code: 0x00</span>
        </div>
      </div>
    </div>
  );
};
