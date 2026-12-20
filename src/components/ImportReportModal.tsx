import React, { useState } from 'react';
import { X, Upload, Copy, Check, Download, ShieldCheck, Cpu, AlertCircle } from 'lucide-react';
import { DIAGNOSE_POWERSHELL_SCRIPT } from '../data/optimizationScript';
import { parseWindowsReportJson, ParsedWindowsTelemetry } from '../services/systemDetector';
import { copyToClipboard } from '../utils/clipboard';

interface ImportReportModalProps {
  isOpen: boolean;
  onClose: () => void;
  onImportSuccess: (parsed: ParsedWindowsTelemetry) => void;
}

export const ImportReportModal: React.FC<ImportReportModalProps> = ({
  isOpen,
  onClose,
  onImportSuccess,
}) => {
  const [jsonInput, setJsonInput] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [copiedCmd, setCopiedCmd] = useState(false);

  if (!isOpen) return null;

  const handleDownloadDiagScript = () => {
    const blob = new Blob([`\uFEFF${DIAGNOSE_POWERSHELL_SCRIPT}`], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'CS2_Diagnose_PC_and_BIOS.ps1';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  };

  const handleDownloadDiagBat = () => {
    const bytes = new TextEncoder().encode(DIAGNOSE_POWERSHELL_SCRIPT);
    const chunks: string[] = [];
    for (let i = 0; i < bytes.length; i += 8192) {
      chunks.push(String.fromCharCode(...bytes.subarray(i, i + 8192)));
    }
    const b64 = btoa(chunks.join(''));
    const batContent = [
      '@echo off',
      'chcp 65001 >nul',
      'set "DIAG_BAT=%~f0"',
      'powershell -NoProfile -ExecutionPolicy Bypass -Command "$b64=((Get-Content -LiteralPath $env:DIAG_BAT | Where-Object { $_ -like \'::PS1:*\' } | Select-Object -First 1) -replace \'^::PS1:\',\'\'); $code=[System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String($b64)); Invoke-Expression $code"',
      'pause',
      'exit /b 0',
      `::PS1:${b64}`,
    ].join('\r\n');
    const blob = new Blob([batContent], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'CS2_Scan_PC_and_BIOS.bat';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  };

  const handleCopyPsScript = () => {
    void copyToClipboard(DIAGNOSE_POWERSHELL_SCRIPT);
    setCopiedCmd(true);
    setTimeout(() => setCopiedCmd(false), 2000);
  };

  const handleFileUpload = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      const content = String(reader.result || '');
      setJsonInput(content);
      try {
        const parsed = parseWindowsReportJson(content);
        setError(null);
        onImportSuccess(parsed);
        onClose();
      } catch (err: unknown) {
        setError((err as Error).message || 'Не удалось прочитать JSON.');
      }
    };
    reader.readAsText(file);
  };

  const handleApplyPaste = () => {
    try {
      const parsed = parseWindowsReportJson(jsonInput);
      setError(null);
      onImportSuccess(parsed);
      onClose();
    } catch (err: unknown) {
      setError((err as Error).message || 'Вставьте корректный JSON-отчет из скрипта диагностики.');
    }
  };

  return (
    <div className="fixed inset-0 z-50 bg-black/80 backdrop-blur-xs flex items-center justify-center p-4">
      <div className="bg-[#0e1117] border border-[#252c3d] rounded-2xl w-full max-w-2xl flex flex-col shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150">
        {/* Header */}
        <div className="px-5 py-3.5 bg-[#131722] border-b border-[#212737] flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <div className="w-8 h-8 rounded-xl bg-amber-500/15 border border-amber-500/30 flex items-center justify-center">
              <Cpu className="w-4 h-4 text-amber-400" />
            </div>
            <div>
              <span className="text-xs font-bold text-slate-100 font-mono block">
                Считать реальный ПК и BIOS (WMI / SMBIOS)
              </span>
              <span className="text-[10px] text-slate-400">
                Браузер из соображений безопасности не видит BIOS и точную частоту ОЗУ — этот скрипт читает их за 2 сек
              </span>
            </div>
          </div>

          <button
            onClick={onClose}
            className="text-slate-400 hover:text-white p-1 rounded-lg hover:bg-[#1f2535] transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Body */}
        <div className="p-5 space-y-4 text-xs overflow-y-auto max-h-[80vh]">
          <div className="p-3 rounded-xl bg-[#141824] border border-[#21283b] space-y-2.5">
            <div className="flex items-center justify-between">
              <span className="font-bold text-slate-200">Шаг 1. Запустите Read-Only сканер на вашем Windows ПК</span>
              <span className="text-[10px] text-emerald-400 font-mono flex items-center gap-1">
                <ShieldCheck className="w-3.5 h-3.5" />
                Только чтение · 0 изменений
              </span>
            </div>
            <p className="text-[11px] text-slate-400 leading-relaxed">
              Скрипт считает модель CPU, GPU (+ точный VRAM), частоту ОЗУ (XMP/EXPO), материнскую плату, версию BIOS, UEFI/Secure Boot/TPM, VBS, ReBAR, схему питания и ожидающие драйверы WHQL, и автоматически скопирует результат в буфер обмена.
            </p>
            <div className="flex flex-wrap items-center gap-2 pt-1">
              <button
                onClick={handleDownloadDiagScript}
                className="flex items-center gap-1.5 bg-amber-500 hover:bg-amber-400 text-slate-950 font-bold px-3 py-1.5 rounded-lg transition-colors cursor-pointer"
              >
                <Download className="w-3.5 h-3.5" />
                <span>Скачать CS2_Diagnose.ps1</span>
              </button>
              <button
                onClick={handleDownloadDiagBat}
                className="flex items-center gap-1.5 bg-[#1b2130] hover:bg-[#232b3e] text-slate-200 font-semibold px-3 py-1.5 rounded-lg border border-[#2c364d] transition-colors cursor-pointer"
              >
                <Download className="w-3.5 h-3.5 text-emerald-400" />
                <span>Скачать .BAT (запуск в 1 клик)</span>
              </button>
              <button
                onClick={handleCopyPsScript}
                className="flex items-center gap-1.5 bg-[#1b2130] hover:bg-[#232b3e] text-slate-300 px-3 py-1.5 rounded-lg border border-[#2c364d] transition-colors cursor-pointer"
              >
                {copiedCmd ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
                <span>{copiedCmd ? 'Код скопирован' : 'Копировать PowerShell-код'}</span>
              </button>
            </div>
          </div>

          <div className="p-3 rounded-xl bg-[#141824] border border-[#21283b] space-y-2.5">
            <div className="flex items-center justify-between">
              <span className="font-bold text-slate-200">Шаг 2. Вставьте скопированный JSON или выберите pc_report.json</span>
              <label className="flex items-center gap-1.5 text-amber-400 hover:text-amber-300 cursor-pointer font-semibold">
                <Upload className="w-3.5 h-3.5" />
                <span>Загрузить файл</span>
                <input type="file" accept=".json,.txt" onChange={handleFileUpload} className="hidden" />
              </label>
            </div>

            <textarea
              value={jsonInput}
              onChange={(e) => setJsonInput(e.target.value)}
              placeholder='Нажмите Ctrl+V, чтобы вставить JSON из буфера обмена (например: {"Cpu": "AMD Ryzen...", "Bios": {...}})'
              className="w-full h-32 bg-[#0a0c10] border border-[#1f2636] rounded-lg p-2.5 font-mono text-[11px] text-slate-200 focus:outline-none focus:border-amber-500 resize-none"
            />

            {error && (
              <div className="flex items-center gap-2 text-rose-400 text-[11px]">
                <AlertCircle className="w-3.5 h-3.5 shrink-0" />
                <span>{error}</span>
              </div>
            )}

            <div className="flex justify-end gap-2">
              <button
                onClick={onClose}
                className="px-3 py-1.5 rounded-lg text-slate-400 hover:text-slate-200 hover:bg-[#1a1f2c] transition-colors cursor-pointer"
              >
                Отмена
              </button>
              <button
                onClick={handleApplyPaste}
                disabled={!jsonInput.trim()}
                className="px-4 py-1.5 rounded-lg bg-emerald-600 hover:bg-emerald-500 text-white font-bold transition-colors disabled:opacity-40 cursor-pointer"
              >
                Загрузить данные моего ПК и BIOS
              </button>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};
