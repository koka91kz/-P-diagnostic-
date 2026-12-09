import React, { useState } from 'react';
import { OptimizationState, OptimizationStep } from '../types';
import { Zap, Play, RotateCcw, Check, Terminal, Shield, ChevronDown, ChevronUp, Download } from 'lucide-react';

interface OptimizationBlockProps {
  optimizationState: OptimizationState;
  onStartOptimization: () => void;
  onLaunchCS2AndExit: () => void;
  onRevertSettings: () => void;
  onOpenExecutionLogs: () => void;
  onOpenScriptExport: () => void;
  onDownloadWindowsBundle: () => void;
}

export const OptimizationBlock: React.FC<OptimizationBlockProps> = ({
  optimizationState,
  onStartOptimization,
  onLaunchCS2AndExit,
  onRevertSettings,
  onOpenExecutionLogs,
  onOpenScriptExport,
  onDownloadWindowsBundle,
}) => {
  const [expandedStepId, setExpandedStepId] = useState<number | null>(null);

  const isRunning = optimizationState.status === 'running';
  const isCompleted = optimizationState.status === 'completed';

  const toggleStep = (id: number) => {
    setExpandedStepId(expandedStepId === id ? null : id);
  };

  return (
    <div className="bg-[#12151d] border border-[#1f2533] rounded-xl p-5 shadow-lg flex flex-col justify-between">
      <div>
        {/* Title & Status */}
        <div className="flex items-center justify-between mb-3">
          <div className="flex items-center gap-2">
            <span className="text-[11px] font-bold text-slate-400 uppercase tracking-wider font-mono">
              3. Главная соревновательная оптимизация (Safe-by-Design)
            </span>
            <span className="text-[10px] text-slate-400 font-mono">
              Windows 10/11 · 0% Background Load
            </span>
          </div>

          <div className="flex items-center gap-2">
            <button
              onClick={onOpenExecutionLogs}
              className="flex items-center gap-1.5 text-xs text-slate-400 hover:text-slate-200 bg-[#161a24] hover:bg-[#1e2330] px-2.5 py-1 rounded-md border border-[#232938] transition-colors font-mono"
            >
              <Terminal className="w-3.5 h-3.5 text-amber-400" />
              <span>Консоль команд ({optimizationState.logs.length})</span>
            </button>
            <button
              onClick={onOpenScriptExport}
              className="flex items-center gap-1 text-xs text-slate-400 hover:text-slate-200 bg-[#161a24] hover:bg-[#1e2330] px-2.5 py-1 rounded-md border border-[#232938] transition-colors font-mono"
            >
              <Download className="w-3 h-3 text-emerald-400" />
              <span>Скачать .bat / .ps1</span>
            </button>
          </div>
        </div>

        {/* 5-Step Checklist with Animated State */}
        <div className="space-y-2 mb-5">
          {optimizationState.steps.map((step: OptimizationStep, index: number) => {
            const isCurrent = isRunning && optimizationState.currentStepIndex === index;
            const isDone = step.status === 'completed';
            const isPending = step.status === 'pending';

            return (
              <div
                key={step.id}
                className={`rounded-lg border transition-all ${
                  isCurrent
                    ? 'bg-amber-950/20 border-amber-500/40 shadow-xs'
                    : isDone
                      ? 'bg-[#151a24] border-[#222a3b]'
                      : 'bg-[#141720] border-[#1d222f] opacity-75'
                }`}
              >
                <div
                  onClick={() => toggleStep(step.id)}
                  className="p-2.5 flex items-center justify-between cursor-pointer select-none"
                >
                  <div className="flex items-center gap-3">
                    {/* Status Icon */}
                    <div
                      className={`w-5 h-5 rounded-md flex items-center justify-center text-xs font-bold shrink-0 transition-colors ${
                        isDone
                          ? 'bg-emerald-500/20 text-emerald-400 border border-emerald-500/40'
                          : isCurrent
                            ? 'bg-amber-500/20 text-amber-400 border border-amber-500/40 animate-pulse'
                            : 'bg-slate-800 text-slate-500 border border-slate-700'
                      }`}
                    >
                      {isDone ? (
                        <Check className="w-3.5 h-3.5 stroke-[2.5]" />
                      ) : isCurrent ? (
                        <span className="inline-block w-2 h-2 rounded-full bg-amber-400" />
                      ) : (
                        <span>{step.id}</span>
                      )}
                    </div>

                    <div>
                      <div className="flex items-center gap-2">
                        <span className={`text-xs font-semibold ${isDone ? 'text-slate-200' : 'text-slate-300'}`}>
                          {step.title}
                        </span>
                        <span className="text-[10px] text-slate-400 font-mono hidden sm:inline">
                          · {step.subtitle}
                        </span>
                      </div>
                      <p className="text-[11px] text-slate-400 leading-tight">
                        {step.technicalDetails}
                      </p>
                    </div>
                  </div>

                  <div className="flex items-center gap-2 shrink-0">
                    {isDone && (
                      <span className="text-[10px] font-mono text-emerald-400 font-semibold">
                        Применено
                      </span>
                    )}
                    {isCurrent && (
                      <span className="text-[10px] font-mono text-amber-400 font-semibold animate-pulse">
                        Выполняется...
                      </span>
                    )}
                    {expandedStepId === step.id ? (
                      <ChevronUp className="w-4 h-4 text-slate-400" />
                    ) : (
                      <ChevronDown className="w-4 h-4 text-slate-400" />
                    )}
                  </div>
                </div>

                {/* Expanded Command Details */}
                {expandedStepId === step.id && (
                  <div className="px-3 pb-3 pt-1 border-t border-[#1d2331] text-[11px] bg-[#0c0e14]/70 rounded-b-lg">
                    <div className="flex items-center justify-between text-slate-400 mb-1 font-mono text-[10px]">
                      <span>ТОЧНАЯ КОМАНДА / КЛЮЧ РЕЕСТРА:</span>
                      <span>Safe-by-Design</span>
                    </div>
                    <pre className="p-2 bg-[#090b0f] text-amber-300/90 font-mono text-[10px] rounded border border-[#1b212e] overflow-x-auto whitespace-pre-wrap">
                      {step.commandPreview}
                    </pre>
                  </div>
                )}
              </div>
            );
          })}
        </div>
      </div>

      {/* Action Buttons Section */}
      <div className="pt-2 border-t border-[#1e2330]">
        {!isCompleted ? (
          <div className="flex flex-col sm:flex-row items-center gap-3">
            <button
              onClick={onStartOptimization}
              disabled={isRunning}
              className={`w-full py-3.5 px-6 rounded-xl font-bold text-sm tracking-wide transition-all shadow-md flex items-center justify-center gap-2 cursor-pointer ${
                isRunning
                  ? 'bg-amber-600/50 text-slate-300 cursor-not-allowed'
                  : 'bg-amber-500 hover:bg-amber-400 text-slate-950 hover:shadow-amber-500/20 active:scale-[0.99]'
              }`}
            >
              <Zap className={`w-4 h-4 ${isRunning ? 'animate-bounce' : 'fill-slate-950'}`} />
              <span>
                {isRunning
                  ? `Оптимизация... Шаг ${optimizationState.currentStepIndex + 1} из 5`
                  : 'Повысить стабильность FPS и улучшить регистрацию'}
              </span>
            </button>
          </div>
        ) : (
          <div className="space-y-3">
            <div className="p-3 bg-emerald-950/20 border border-emerald-500/30 rounded-xl flex flex-col sm:flex-row sm:items-center justify-between gap-2">
              <div className="flex items-center gap-2.5">
                <div className="w-8 h-8 rounded-lg bg-emerald-500/20 border border-emerald-500/30 flex items-center justify-center shrink-0">
                  <Check className="w-4 h-4 text-emerald-400" />
                </div>
                <div>
                  <span className="text-xs font-bold text-emerald-300 block">
                    План оптимизации сформирован и проверен
                  </span>
                  <span className="text-[11px] text-slate-400">
                    Скачайте готовый пакет и запустите <code className="text-amber-300">1_Optimize_CS2.bat</code> от Администратора (или соберите .EXE).
                  </span>
                </div>
              </div>
              <span className="text-xs font-mono font-bold text-emerald-400 shrink-0">
                Готово к запуску
              </span>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <button
                onClick={onDownloadWindowsBundle}
                className="w-full py-3.5 px-4 rounded-xl font-bold text-xs tracking-wide bg-amber-500 hover:bg-amber-400 text-slate-950 shadow-md transition-all flex items-center justify-center gap-2 cursor-pointer"
              >
                <Download className="w-4 h-4" />
                <span>Скачать и применить на ПК (.ZIP с .BAT)</span>
              </button>

              <button
                onClick={onLaunchCS2AndExit}
                className="w-full py-3.5 px-4 rounded-xl font-bold text-xs tracking-wide bg-emerald-500 hover:bg-emerald-400 text-slate-950 shadow-md transition-all flex items-center justify-center gap-2 cursor-pointer"
              >
                <Play className="w-4 h-4 fill-slate-950" />
                <span>Закрыть программу и запустить CS2</span>
              </button>
            </div>
          </div>
        )}

        {/* Footer: Revert settings button & Zero footprint declaration */}
        <div className="flex items-center justify-between mt-3 text-[11px] text-slate-400">
          <div className="flex items-center gap-1.5">
            <Shield className="w-3.5 h-3.5 text-slate-400" />
            <span>
              Zero Background Footprint: программа не висит в трее и выгружается с кодом 0
            </span>
          </div>

          <button
            onClick={onRevertSettings}
            className="flex items-center gap-1 text-slate-400 hover:text-amber-400 transition-colors cursor-pointer underline decoration-dotted"
            title="Восстановить заводские значения Windows из Backups/restore.reg"
          >
            <RotateCcw className="w-3 h-3" />
            <span>Вернуть исходные настройки</span>
          </button>
        </div>
      </div>
    </div>
  );
};
