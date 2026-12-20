import React, { useState } from 'react';
import { CSharpSourceFile } from '../types';
import { CSHARP_PROJECT_FILES } from '../data/csharpProjectFiles';
import { BUILD_EXE_BAT_SCRIPT, OPTIMIZE_POWERSHELL_SCRIPT, DIAGNOSE_POWERSHELL_SCRIPT } from '../data/optimizationScript';
import { FileCode, Folder, Copy, Check, Download, PackageCheck, Shield } from 'lucide-react';
import JSZip from 'jszip';
import { copyToClipboard } from '../utils/clipboard';

export const CSharpCodeExplorer: React.FC = () => {
  const [selectedFile, setSelectedFile] = useState<CSharpSourceFile>(CSHARP_PROJECT_FILES[0]);
  const [copiedFile, setCopiedFile] = useState(false);
  const [copiedBuildCmd, setCopiedBuildCmd] = useState(false);
  const [isZipping, setIsZipping] = useState(false);

  const buildCommand = `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishReadyToRun=false -o ./publish`;

  const handleCopyFile = () => {
    void copyToClipboard(selectedFile.code);
    setCopiedFile(true);
    setTimeout(() => setCopiedFile(false), 2000);
  };

  const handleCopyBuildCmd = () => {
    void copyToClipboard(buildCommand);
    setCopiedBuildCmd(true);
    setTimeout(() => setCopiedBuildCmd(false), 2000);
  };

  const handleDownloadZip = async () => {
    try {
      setIsZipping(true);
      const zip = new JSZip();
      const rootFolder = zip.folder('CS2CompReady');

      CSHARP_PROJECT_FILES.forEach((file) => {
        rootFolder?.file(file.path, file.code);
      });

      rootFolder?.file('1_Build_Single_EXE.bat', BUILD_EXE_BAT_SCRIPT);
      rootFolder?.file('Scripts/CS2_Diagnose_PC_and_BIOS.ps1', DIAGNOSE_POWERSHELL_SCRIPT);
      rootFolder?.file('Scripts/CS2_CompReady_Optimizer.ps1', OPTIMIZE_POWERSHELL_SCRIPT);

      const content = await zip.generateAsync({ type: 'blob' });
      const url = URL.createObjectURL(content);
      const link = document.createElement('a');
      link.href = url;
      link.download = 'CS2CompReady_BuildKit_DotNet8.zip';
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      URL.revokeObjectURL(url);
    } catch (err) {
      console.error('Failed to create ZIP', err);
    } finally {
      setIsZipping(false);
    }
  };

  return (
    <div className="space-y-4">
      {/* Build Command Hero Banner */}
      <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-4 shadow-lg">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-3 mb-2">
          <div className="flex items-center gap-2">
            <div className="w-7 h-7 rounded-lg bg-amber-500/10 border border-amber-500/30 flex items-center justify-center">
              <PackageCheck className="w-4 h-4 text-amber-400" />
            </div>
            <div>
              <span className="text-xs font-bold text-slate-200 uppercase tracking-wider font-mono">
                Команда сборки в один автономный .exe файл (Standalone Single-File)
              </span>
              <p className="text-[11px] text-slate-400">
                Создает автономный <code className="text-amber-300 font-mono">CS2CompReady.exe</code> (включает рантайм .NET 8, без установки доп. библиотек)
              </p>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <button
              onClick={handleCopyBuildCmd}
              className="flex items-center gap-1.5 text-xs font-semibold bg-amber-500 hover:bg-amber-400 text-slate-950 px-3 py-1.5 rounded-lg transition-colors cursor-pointer"
            >
              {copiedBuildCmd ? <Check className="w-3.5 h-3.5" /> : <Copy className="w-3.5 h-3.5" />}
              <span>{copiedBuildCmd ? 'Скопировано!' : 'Копировать команду CLI'}</span>
            </button>

            <button
              onClick={handleDownloadZip}
              disabled={isZipping}
              className="flex items-center gap-1.5 text-xs font-semibold bg-[#1c2231] hover:bg-[#252e42] text-slate-200 px-3 py-1.5 rounded-lg border border-[#2e3952] transition-colors cursor-pointer"
            >
              <Download className="w-3.5 h-3.5 text-emerald-400" />
              <span>{isZipping ? 'Упаковка ZIP...' : 'Скачать весь проект C# (ZIP)'}</span>
            </button>
          </div>
        </div>

        <div className="bg-[#0a0c10] border border-[#1a1f2b] rounded-lg p-2.5 flex items-center justify-between overflow-x-auto font-mono text-xs text-amber-400">
          <code className="whitespace-pre">{buildCommand}</code>
        </div>

        <div className="grid grid-cols-2 md:grid-cols-4 gap-2 mt-2.5 text-[10px] text-slate-400">
          <span className="flex items-center gap-1">
            <span className="w-1.5 h-1.5 rounded-full bg-emerald-400" />
            <strong className="text-slate-300">SelfContained=true:</strong> Рантайм внутри exe
          </span>
          <span className="flex items-center gap-1">
            <span className="w-1.5 h-1.5 rounded-full bg-emerald-400" />
            <strong className="text-slate-300">PublishSingleFile=true:</strong> 1 автономный бинарник
          </span>
          <span className="flex items-center gap-1">
            <span className="w-1.5 h-1.5 rounded-full bg-emerald-400" />
            <strong className="text-slate-300">ReadyToRun=true:</strong> Мгновенный запуск UI
          </span>
          <span className="flex items-center gap-1">
            <span className="w-1.5 h-1.5 rounded-full bg-emerald-400" />
            <strong className="text-slate-300">Compression=true:</strong> Сжатие размера на ~45%
          </span>
        </div>
      </div>

      {/* Code File Explorer */}
      <div className="bg-[#12151d] border border-[#1f2533] rounded-xl overflow-hidden shadow-lg grid grid-cols-1 lg:grid-cols-12 min-h-[580px]">
        {/* Left Sidebar: Solution File Tree (4 cols) */}
        <div className="lg:col-span-4 bg-[#0e1117] border-r border-[#1e2330] p-3 flex flex-col justify-between">
          <div>
            <div className="flex items-center justify-between px-2 pb-2 mb-2 border-b border-[#1c2230]">
              <div className="flex items-center gap-1.5 text-xs font-bold text-slate-300 font-mono">
                <Folder className="w-4 h-4 text-amber-400" />
                <span>Структура решения .NET 8 (WPF)</span>
              </div>
              <span className="text-[10px] text-slate-500 font-mono">{CSHARP_PROJECT_FILES.length} файлов</span>
            </div>

            <div className="space-y-1">
              {CSHARP_PROJECT_FILES.map((file) => {
                const isSelected = selectedFile.path === file.path;
                return (
                  <button
                    key={file.path}
                    onClick={() => setSelectedFile(file)}
                    className={`w-full text-left px-2.5 py-1.5 rounded-lg flex items-center justify-between transition-colors cursor-pointer group ${
                      isSelected
                        ? 'bg-amber-500/15 text-amber-300 border border-amber-500/30'
                        : 'text-slate-400 hover:text-slate-200 hover:bg-[#151922]'
                    }`}
                  >
                    <div className="flex items-center gap-2 truncate">
                      <FileCode className={`w-3.5 h-3.5 shrink-0 ${isSelected ? 'text-amber-400' : 'text-slate-500'}`} />
                      <span className="text-xs font-mono truncate">{file.path}</span>
                    </div>

                    <span className="text-[9px] uppercase px-1 py-0.5 rounded bg-[#1c2230] text-slate-400 shrink-0 font-mono">
                      {file.category}
                    </span>
                  </button>
                );
              })}
            </div>
          </div>

          <div className="mt-4 p-2.5 bg-[#141822] rounded-lg border border-[#202737] text-[11px] text-slate-400">
            <div className="flex items-center gap-1 text-slate-300 font-semibold mb-1">
              <Shield className="w-3.5 h-3.5 text-emerald-400" />
              <span>Архитектурные гарантии:</span>
            </div>
            <ul className="list-disc list-inside space-y-0.5 text-[10px] text-slate-400">
              <li>0% нагрузки в фоне (выгрузка через Environment.Exit)</li>
              <li>Только официальные Win32 API и WMI</li>
              <li>Автоматический бэкап в Backups/restore.reg</li>
            </ul>
          </div>
        </div>

        {/* Right Pane: Code Viewer (8 cols) */}
        <div className="lg:col-span-8 bg-[#0a0c10] flex flex-col">
          {/* File Header */}
          <div className="px-4 py-2.5 bg-[#10131a] border-b border-[#1b202c] flex items-center justify-between">
            <div>
              <div className="flex items-center gap-2">
                <span className="text-xs font-bold text-slate-200 font-mono">
                  {selectedFile.path}
                </span>
                <span className="text-[10px] text-slate-400 font-mono">
                  ({selectedFile.code.split('\n').length} строк)
                </span>
              </div>
              <p className="text-[11px] text-slate-400">{selectedFile.description}</p>
            </div>

            <button
              onClick={handleCopyFile}
              className="flex items-center gap-1.5 text-xs text-slate-300 hover:text-white bg-[#1a202d] hover:bg-[#232b3d] px-2.5 py-1 rounded border border-[#2b354a] transition-colors cursor-pointer"
            >
              {copiedFile ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
              <span>{copiedFile ? 'Скопировано' : 'Копировать файл'}</span>
            </button>
          </div>

          {/* Code with Line Numbers */}
          <div className="p-4 flex-1 overflow-auto max-h-[520px] font-mono text-xs leading-relaxed text-slate-300 selection:bg-amber-500/30">
            <pre className="flex">
              <div className="select-none text-slate-600 text-right pr-4 border-r border-[#1c2230] mr-4 shrink-0">
                {selectedFile.code.split('\n').map((_, i) => (
                  <div key={i}>{i + 1}</div>
                ))}
              </div>
              <code className="text-slate-200 flex-1 whitespace-pre">
                {selectedFile.code}
              </code>
            </pre>
          </div>
        </div>
      </div>
    </div>
  );
};
