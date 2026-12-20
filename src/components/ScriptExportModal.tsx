import React, { useState } from 'react';
import { X, Download, Copy, Check, FileTerminal, ShieldCheck, AlertCircle } from 'lucide-react';
import {
  OPTIMIZE_POWERSHELL_SCRIPT,
  LAUNCH_BAT_SCRIPT,
  RESTORE_REG_CONTENT,
  REVERT_POWERSHELL_SCRIPT,
} from '../data/optimizationScript';
import { copyToClipboard } from '../utils/clipboard';

interface ScriptExportModalProps {
  isOpen: boolean;
  onClose: () => void;
}

export const ScriptExportModal: React.FC<ScriptExportModalProps> = ({ isOpen, onClose }) => {
  const [activeScript, setActiveScript] = useState<'bat' | 'ps1' | 'reg' | 'revert'>('bat');
  const [copied, setCopied] = useState(false);

  if (!isOpen) return null;

  const getScriptContent = () => {
    switch (activeScript) {
      case 'bat':
        return {
          filename: 'CS2_CompReady_1Click_Runner.bat',
          content: LAUNCH_BAT_SCRIPT,
          mime: 'text/plain',
          desc: 'Пакетный файл с автоматическим запросом UAC администратора и запуском PowerShell твиков.',
        };
      case 'ps1':
        return {
          filename: 'CS2_CompReady_Optimizer.ps1',
          content: OPTIMIZE_POWERSHELL_SCRIPT,
          mime: 'text/plain',
          desc: 'Чистый PowerShell скрипт: powercfg, QoS DSCP 46 для cs2.exe, MMCSS Games Priority 8/6, Unpark Cores.',
        };
      case 'reg':
        return {
          filename: 'restore.reg',
          content: RESTORE_REG_CONTENT,
          mime: 'application/octet-stream',
          desc: 'Резервная копия реестра Windows (SystemProfile, Tasks\\Games, Mouse Acceleration).',
        };
      case 'revert':
        return {
          filename: 'CS2_CompReady_Revert.ps1',
          content: REVERT_POWERSHELL_SCRIPT,
          mime: 'text/plain',
          desc: 'Скрипт 100% безопасного отката: восстанавливает стандартный Balanced план и убирает QoS.',
        };
    }
  };

  const current = getScriptContent();

  const handleDownload = () => {
    const formatted =
      activeScript === 'ps1' || activeScript === 'revert'
        ? `\uFEFF${current.content}`
        : current.content.replace(/\r?\n/g, '\r\n');
    const blob = new Blob([formatted], { type: `${current.mime};charset=utf-8` });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = current.filename;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(url);
  };

  const handleCopy = () => {
    void copyToClipboard(current.content);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/75 backdrop-blur-xs flex items-center justify-center p-4">
      <div className="bg-[#0e1117] border border-[#232938] rounded-xl w-full max-w-3xl max-h-[85vh] flex flex-col shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150">
        {/* Header */}
        <div className="px-5 py-3.5 bg-[#131722] border-b border-[#212737] flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <div className="w-7 h-7 rounded-lg bg-emerald-500/10 border border-emerald-500/30 flex items-center justify-center">
              <FileTerminal className="w-4 h-4 text-emerald-400" />
            </div>
            <div>
              <span className="text-xs font-bold text-slate-200 font-mono block">
                Запустить оптимизацию на моем ПК прямо сейчас
              </span>
              <span className="text-[10px] text-slate-400">
                Готовые скрипты для Windows 10/11 без установки Visual Studio или .NET SDK
              </span>
            </div>
          </div>

          <button
            onClick={onClose}
            className="text-slate-400 hover:text-white p-1 rounded hover:bg-[#1f2535] transition-colors"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Script Selection Tabs */}
        <div className="px-5 py-2.5 bg-[#10131b] border-b border-[#1b202c] flex items-center gap-2 overflow-x-auto">
          <button
            onClick={() => setActiveScript('bat')}
            className={`px-3 py-1.5 rounded-lg text-xs font-mono font-medium transition-colors ${
              activeScript === 'bat'
                ? 'bg-amber-500/20 text-amber-300 border border-amber-500/40'
                : 'text-slate-400 hover:text-slate-200 hover:bg-[#161a24]'
            }`}
          >
            .BAT (1-Click Запуск с правами Admin)
          </button>

          <button
            onClick={() => setActiveScript('ps1')}
            className={`px-3 py-1.5 rounded-lg text-xs font-mono font-medium transition-colors ${
              activeScript === 'ps1'
                ? 'bg-amber-500/20 text-amber-300 border border-amber-500/40'
                : 'text-slate-400 hover:text-slate-200 hover:bg-[#161a24]'
            }`}
          >
            .PS1 (PowerShell Скрипт)
          </button>

          <button
            onClick={() => setActiveScript('reg')}
            className={`px-3 py-1.5 rounded-lg text-xs font-mono font-medium transition-colors ${
              activeScript === 'reg'
                ? 'bg-amber-500/20 text-amber-300 border border-amber-500/40'
                : 'text-slate-400 hover:text-slate-200 hover:bg-[#161a24]'
            }`}
          >
            restore.reg (Файл бэкапа реестра)
          </button>

          <button
            onClick={() => setActiveScript('revert')}
            className={`px-3 py-1.5 rounded-lg text-xs font-mono font-medium transition-colors ${
              activeScript === 'revert'
                ? 'bg-amber-500/20 text-amber-300 border border-amber-500/40'
                : 'text-slate-400 hover:text-slate-200 hover:bg-[#161a24]'
            }`}
          >
            revert.ps1 (Скрипт отката)
          </button>
        </div>

        {/* Script Content Viewer */}
        <div className="p-4 flex-1 overflow-hidden flex flex-col bg-[#0a0c10]">
          <div className="flex items-center justify-between pb-2 mb-2 border-b border-[#1b202c]">
            <div className="flex items-center gap-2">
              <span className="text-xs font-mono font-semibold text-emerald-400">
                {current.filename}
              </span>
              <span className="text-[11px] text-slate-400 hidden sm:inline">
                {current.desc}
              </span>
            </div>

            <div className="flex items-center gap-2">
              <button
                onClick={handleCopy}
                className="flex items-center gap-1.5 text-xs text-slate-300 hover:text-white bg-[#1a202d] hover:bg-[#232b3d] px-2.5 py-1 rounded border border-[#2b354a] transition-colors cursor-pointer"
              >
                {copied ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
                <span>{copied ? 'Скопировано' : 'Копировать'}</span>
              </button>

              <button
                onClick={handleDownload}
                className="flex items-center gap-1.5 text-xs font-semibold bg-emerald-600 hover:bg-emerald-500 text-white px-3 py-1 rounded transition-colors cursor-pointer"
              >
                <Download className="w-3.5 h-3.5" />
                <span>Скачать {current.filename}</span>
              </button>
            </div>
          </div>

          <pre className="p-3 bg-[#07090d] text-slate-200 font-mono text-xs rounded-lg border border-[#181d26] overflow-auto flex-1 leading-relaxed selection:bg-amber-500/30">
            {current.content}
          </pre>
        </div>

        {/* How to run guide */}
        <div className="px-5 py-3 bg-[#11141d] border-t border-[#1f2535] text-xs text-slate-400">
          <div className="flex items-start gap-2">
            <ShieldCheck className="w-4 h-4 text-emerald-400 shrink-0 mt-0.5" />
            <div>
              <strong className="text-slate-200">Как применить на вашем ПК за 5 секунд:</strong>
              <p className="text-[11px] text-slate-400 mt-0.5">
                1. Нажмите «Скачать .BAT» или «Скачать .PS1» → 2. Нажмите правой кнопкой мыши по файлу и выберите <strong>«Запуск от имени администратора»</strong> → 3. Скрипт мгновенно настроит электропитание, QoS для CS2 и выгрузится из памяти без какого-либо фонового процесса.
              </p>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};
