import React, { useState } from 'react';
import {
  PRE_MATCH_STEPS,
  PreMatchLiveContext,
  RoadmapStepStatus,
  evaluateRoadmapStatus,
} from '../../data/preMatchRoadmap';
import { SidebarNavKey } from '../Sidebar';
import {
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Compass,
  Play,
  RotateCcw,
  SkipForward,
  ArrowRight,
  Clock,
} from 'lucide-react';

interface MatchRoadmapPanelProps {
  liveContext: PreMatchLiveContext;
  manualDoneIds: string[];
  skippedIds: string[];
  activeStepIndex: number;
  onSelectStepIndex: (idx: number) => void;
  onToggleManualDone: (stepId: string) => void;
  onSkipStep: (stepId: string) => void;
  onResetAll: () => void;
  onExecuteStepAction: (actionKey: string, stepId: string) => void;
  onOpenSection: (nav: SidebarNavKey) => void;
}

export const MatchRoadmapPanel: React.FC<MatchRoadmapPanelProps> = ({
  liveContext,
  manualDoneIds,
  skippedIds,
  activeStepIndex,
  onSelectStepIndex,
  onToggleManualDone,
  onSkipStep,
  onResetAll,
  onExecuteStepAction,
  onOpenSection,
}) => {
  const [filterMode, setFilterMode] = useState<'all' | 'pending'>('all');

  const total = PRE_MATCH_STEPS.length;
  const statuses: RoadmapStepStatus[] = PRE_MATCH_STEPS.map((s) =>
    evaluateRoadmapStatus(s, manualDoneIds, skippedIds, liveContext)
  );
  const doneCount = statuses.filter((st) => st === 'done').length;
  const pct = total > 0 ? Math.round((doneCount / total) * 100) : 0;

  const safeIdx = Math.max(0, Math.min(total - 1, activeStepIndex));
  const activeStep = PRE_MATCH_STEPS[safeIdx];
  const activeStatus = statuses[safeIdx];

  return (
    <div className="space-y-5">
      {/* Progress Summary Header */}
      <section className="rounded-2xl bg-[#131B2E]/90 border border-[#10B981]/35 p-5 sm:p-6">
        <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-4">
          <div className="space-y-1">
            <div className="flex items-center gap-2 text-[#34D399]">
              <Compass className="w-5 h-5 shrink-0" />
              <h2 className="text-base sm:text-lg font-extrabold text-white">
                Пошаговая подготовка к матчу и запуску игры
              </h2>
            </div>
            <p className="text-xs text-slate-300 leading-relaxed max-w-2xl">
              Выполняйте шаги с 1 по {total} по порядку: программа сама отслеживает выполненные настройки и подсказывает, куда нажать дальше.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2 shrink-0">
            <span className="text-xs font-mono font-bold text-[#10B981] tabular-nums mr-2">
              Выполнено {doneCount} из {total} ({pct}%)
            </span>

            <div className="flex items-center p-1 rounded-lg bg-[#0B0F19] border border-white/10">
              <button
                onClick={() => setFilterMode('all')}
                className={`px-3 py-1 rounded-md text-xs font-semibold transition-colors cursor-pointer ${
                  filterMode === 'all'
                    ? 'bg-[#2563EB] text-white'
                    : 'text-slate-400 hover:text-slate-200'
                }`}
              >
                Все {total} шагов
              </button>
              <button
                onClick={() => setFilterMode('pending')}
                className={`px-3 py-1 rounded-md text-xs font-semibold transition-colors cursor-pointer ${
                  filterMode === 'pending'
                    ? 'bg-[#2563EB] text-white'
                    : 'text-slate-400 hover:text-slate-200'
                }`}
              >
                Осталось ({total - doneCount})
              </button>
            </div>

            <button
              onClick={onResetAll}
              className="px-3 py-1.5 rounded-lg bg-[#29151B] hover:bg-rose-950/70 text-rose-200 border border-rose-800/60 text-xs font-semibold flex items-center gap-1.5 cursor-pointer"
            >
              <RotateCcw className="w-3.5 h-3.5" />
              <span>Сбросить отметки</span>
            </button>
          </div>
        </div>

        <div className="mt-4 h-2 w-full rounded-full bg-[#0B0F19] overflow-hidden">
          <div
            className="h-full bg-[#10B981] transition-all duration-300"
            style={{ width: `${pct}%` }}
          />
        </div>
      </section>

      {/* Active Step Spotlight Card */}
      <section className="rounded-2xl bg-[#0F172A]/95 border border-[#3B82F6]/50 p-5 sm:p-6 space-y-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex flex-wrap items-center gap-2.5 text-xs">
            <span className="font-mono font-extrabold text-white bg-[#1E40AF] px-2.5 py-1 rounded-md tabular-nums">
              Шаг {activeStep.number} / {total}
            </span>
            <span className="text-blue-300 font-semibold">{activeStep.phase}</span>
            <span className="text-slate-600" aria-hidden="true">·</span>
            <span className="text-amber-300 font-semibold">{activeStep.priorityLabel}</span>
          </div>

          <div
            className={`flex items-center gap-1.5 text-xs font-bold tabular-nums ${
              activeStatus === 'done'
                ? 'text-[#34D399]'
                : activeStatus === 'skipped'
                  ? 'text-slate-400'
                  : 'text-amber-400'
            }`}
          >
            {activeStatus === 'done' ? (
              <>
                <CheckCircle2 className="w-4 h-4" />
                <span>Выполнено</span>
              </>
            ) : activeStatus === 'skipped' ? (
              <>
                <SkipForward className="w-4 h-4" />
                <span>Пропущено</span>
              </>
            ) : (
              <>
                <Clock className="w-4 h-4" />
                <span>Ожидает выполнения</span>
              </>
            )}
          </div>
        </div>

        <h3 className="text-lg sm:text-xl font-extrabold text-white leading-snug">
          {activeStep.title}
        </h3>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          <div className="rounded-xl bg-[#0B0F19]/80 border border-white/10 p-4 space-y-1.5">
            <div className="text-[11px] font-bold text-[#38BDF8]">Зачем это игроку</div>
            <p className="text-xs text-slate-200 leading-relaxed">{activeStep.whyNeeded}</p>
          </div>
          <div className="rounded-xl bg-[#0B0F19]/80 border border-white/10 p-4 space-y-1.5">
            <div className="text-[11px] font-bold text-[#10B981]">Что и куда нажать</div>
            <p className="text-xs text-slate-200 leading-relaxed">{activeStep.whatToDo}</p>
          </div>
        </div>

        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 pt-1">
          <div className="flex flex-wrap items-center gap-2">
            <button
              onClick={() => onExecuteStepAction(activeStep.actionKey, activeStep.id)}
              className="px-4 py-2.5 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 text-xs font-extrabold flex items-center gap-2 transition-colors cursor-pointer"
            >
              <Play className="w-3.5 h-3.5 fill-current" />
              <span>{activeStep.actionButtonText}</span>
            </button>

            <button
              onClick={() => onOpenSection(activeStep.targetNav)}
              className="px-3.5 py-2.5 rounded-xl bg-[#172554] hover:bg-[#1E3A8A] text-blue-200 border border-blue-500/40 text-xs font-semibold flex items-center gap-1.5 transition-colors cursor-pointer"
            >
              <span>Раздел: {activeStep.targetNavLabel}</span>
              <ArrowRight className="w-3.5 h-3.5" />
            </button>

            <button
              onClick={() => onToggleManualDone(activeStep.id)}
              className={`px-3.5 py-2.5 rounded-xl border text-xs font-bold flex items-center gap-1.5 transition-colors cursor-pointer ${
                activeStatus === 'done'
                  ? 'bg-[#0D241C] text-emerald-300 border-emerald-500/50 hover:bg-emerald-950/60'
                  : 'bg-[#131B2E] text-slate-200 border-white/15 hover:bg-white/10'
              }`}
            >
              <CheckCircle2 className="w-3.5 h-3.5" />
              <span>{activeStatus === 'done' ? 'Снять отметку' : 'Отметить готовым'}</span>
            </button>

            <button
              onClick={() => onSkipStep(activeStep.id)}
              className="px-3 py-2.5 rounded-xl bg-[#131B2E] hover:bg-white/10 text-slate-300 border border-white/10 text-xs font-semibold cursor-pointer"
            >
              Пропустить
            </button>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            <button
              disabled={safeIdx === 0}
              onClick={() => onSelectStepIndex(safeIdx - 1)}
              className="px-3 py-2 rounded-xl bg-[#131B2E] hover:bg-white/10 disabled:opacity-40 text-slate-200 border border-white/10 text-xs font-bold flex items-center gap-1 cursor-pointer disabled:cursor-not-allowed"
            >
              <ChevronLeft className="w-4 h-4" />
              <span>Назад</span>
            </button>
            <button
              disabled={safeIdx >= total - 1}
              onClick={() => onSelectStepIndex(safeIdx + 1)}
              className="px-3.5 py-2 rounded-xl bg-[#2563EB] hover:bg-blue-500 disabled:opacity-40 text-white text-xs font-bold flex items-center gap-1 cursor-pointer disabled:cursor-not-allowed"
            >
              <span>Следующий шаг</span>
              <ChevronRight className="w-4 h-4" />
            </button>
          </div>
        </div>
      </section>

      {/* Complete 14-Step Clickable List */}
      <section className="rounded-2xl bg-[#131B2E]/85 border border-white/10 p-4 sm:p-5 space-y-2.5">
        <div className="text-xs font-bold text-slate-400 px-1 pb-1">
          Все шаги по порядку (нажмите на любой шаг, чтобы перейти к нему)
        </div>

        <div className="space-y-2">
          {PRE_MATCH_STEPS.map((step, idx) => {
            const st = statuses[idx];
            if (filterMode === 'pending' && st === 'done') return null;
            const isSelected = idx === safeIdx;

            return (
              <div
                key={step.id}
                onClick={() => onSelectStepIndex(idx)}
                data-htip-title={`Шаг ${step.number} из ${total}: ${step.title}`}
                data-htip-desc={step.whyNeeded}
                data-htip-result={step.whatToDo}
                className={`rounded-xl border px-3.5 py-3 flex items-center justify-between gap-3 cursor-pointer transition-colors ${
                  isSelected
                    ? 'bg-[#132542] border-[#3B82F6]'
                    : st === 'done'
                      ? 'bg-[#0B1815]/80 border-[#065F46]/60 hover:border-emerald-500/60'
                      : 'bg-[#0B0F19]/80 border-white/10 hover:border-white/25'
                }`}
              >
                <div className="flex items-center gap-3 min-w-0">
                  <span
                    className={`px-2 py-1 rounded-md text-[11px] font-mono font-bold shrink-0 tabular-nums ${
                      st === 'done'
                        ? 'bg-[#0D241C] text-[#34D399]'
                        : isSelected
                          ? 'bg-[#1E40AF] text-white'
                          : 'bg-[#162235] text-slate-200'
                    }`}
                  >
                    {st === 'done' ? `✓ ${step.number}/${total}` : `${step.number}/${total}`}
                  </span>
                  <div className="min-w-0">
                    <div
                      className={`text-xs sm:text-sm font-semibold break-words ${
                        st === 'skipped' ? 'text-slate-400' : 'text-white'
                      }`}
                    >
                      {step.title}
                    </div>
                    <div className="text-[11px] text-slate-400 flex items-center gap-1.5 mt-0.5">
                      <span>{step.phase}</span>
                      <span aria-hidden="true">·</span>
                      <span>{step.priorityLabel}</span>
                    </div>
                  </div>
                </div>

                <button
                  onClick={(e) => {
                    e.stopPropagation();
                    onSelectStepIndex(idx);
                    onExecuteStepAction(step.actionKey, step.id);
                  }}
                  className={`px-3 py-1.5 rounded-lg text-[11px] font-bold shrink-0 cursor-pointer transition-colors ${
                    st === 'done'
                      ? 'bg-[#162235] hover:bg-[#1E3A5F] text-blue-300'
                      : 'bg-[#10B981] hover:bg-emerald-400 text-slate-950'
                  }`}
                >
                  {st === 'done' ? 'Повторить' : 'Сделать'}
                </button>
              </div>
            );
          })}
        </div>
      </section>
    </div>
  );
};
