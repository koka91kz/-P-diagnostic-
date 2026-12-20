import React, { useState } from 'react';
import { TelemetrySample, VfCurvePoint } from '../types/boostlab';
import {
  Activity,
  Sliders,
  Check,
  RotateCcw,
  TrendingUp,
} from 'lucide-react';

interface BoostLabChartsCardProps {
  vfCurve: VfCurvePoint[];
  coreOffsetMhz: number;
  powerLimitPct: number;
  onUpdatePointMhz: (index: number, nextMhz: number) => void;
  onChangeCoreOffset: (offset: number) => void;
  onChangePowerLimit: (limit: number) => void;
  onApplyVfCurve: () => void;
  onResetVfCurve: () => void;
  vfApplied: boolean;
  telemetryHistory: TelemetrySample[];
  fpsBoostActive: boolean;
  onToggleFpsBoostPreview: (val: boolean) => void;
}

export const BoostLabChartsCard: React.FC<BoostLabChartsCardProps> = ({
  vfCurve,
  coreOffsetMhz,
  powerLimitPct,
  onUpdatePointMhz,
  onChangeCoreOffset,
  onChangePowerLimit,
  onApplyVfCurve,
  onResetVfCurve,
  vfApplied,
  telemetryHistory,
  fpsBoostActive,
  onToggleFpsBoostPreview,
}) => {
  const [activeChartTab, setActiveChartTab] = useState<'vf' | 'fps'>('vf');
  const [selectedPointIdx, setSelectedPointIdx] = useState<number>(4);

  // V/F SVG Geometry
  const svgW = 640;
  const svgH = 220;
  const padL = 48;
  const padR = 22;
  const padT = 18;
  const padB = 30;
  const plotW = svgW - padL - padR;
  const plotH = svgH - padT - padB;

  const minMv = 750;
  const maxMv = 1100;
  const minMhz = 1350;
  const maxMhz = 3150;

  const vfCoords = vfCurve.map((pt, i) => {
    const x = padL + ((pt.mv - minMv) / (maxMv - minMv)) * plotW;
    const clampedMhz = Math.max(minMhz, Math.min(maxMhz, pt.mhz));
    const y = padT + (1 - (clampedMhz - minMhz) / (maxMhz - minMhz)) * plotH;
    return { ...pt, x, y, i };
  });

  const vfLinePath = vfCoords
    .map((p, idx) => `${idx === 0 ? 'M' : 'L'} ${p.x.toFixed(1)} ${p.y.toFixed(1)}`)
    .join(' ');
  const vfAreaPath =
    vfCoords.length > 0
      ? `${vfLinePath} L ${vfCoords[vfCoords.length - 1].x.toFixed(1)} ${(padT + plotH).toFixed(1)} L ${vfCoords[0].x.toFixed(1)} ${(padT + plotH).toFixed(1)} Z`
      : '';

  const selectedPt = vfCurve[selectedPointIdx] || vfCurve[0];

  // Live FPS / Temp Geometry
  const latestSample = telemetryHistory[telemetryHistory.length - 1];
  const avgOptimizedFps =
    telemetryHistory.length > 0
      ? Math.round(
          telemetryHistory.reduce((acc, s) => acc + s.fpsOptimized, 0) /
            telemetryHistory.length
        )
      : 0;
  const avgBaselineFps =
    telemetryHistory.length > 0
      ? Math.round(
          telemetryHistory.reduce((acc, s) => acc + s.fpsBaseline, 0) /
            telemetryHistory.length
        )
      : 0;
  const fpsDelta = Math.max(0, avgOptimizedFps - avgBaselineFps);

  const maxFpsAxis = Math.max(
    450,
    ...telemetryHistory.map((s) => Math.max(s.fpsOptimized, s.fpsBaseline) + 40)
  );
  const minFpsAxis = 80;

  const fpsCoords = telemetryHistory.map((s, idx) => {
    const x =
      padL +
      (telemetryHistory.length <= 1 ? 0 : (idx / (telemetryHistory.length - 1)) * plotW);
    const activeFps = fpsBoostActive ? s.fpsOptimized : s.fpsBaseline;
    const yFps =
      padT +
      (1 -
        (Math.max(minFpsAxis, Math.min(maxFpsAxis, activeFps)) - minFpsAxis) /
          (maxFpsAxis - minFpsAxis)) *
        plotH;
    const yBase =
      padT +
      (1 -
        (Math.max(minFpsAxis, Math.min(maxFpsAxis, s.fpsBaseline)) - minFpsAxis) /
          (maxFpsAxis - minFpsAxis)) *
        plotH;
    const yTemp = padT + (1 - Math.max(30, Math.min(95, s.gpuTemp)) / 100) * plotH;
    return { x, yFps, yBase, yTemp, sample: s };
  });

  const activeFpsPath = fpsCoords
    .map((p, i) => `${i === 0 ? 'M' : 'L'} ${p.x.toFixed(1)} ${p.yFps.toFixed(1)}`)
    .join(' ');
  const activeFpsArea =
    fpsCoords.length > 0
      ? `${activeFpsPath} L ${fpsCoords[fpsCoords.length - 1].x.toFixed(1)} ${(padT + plotH).toFixed(1)} L ${fpsCoords[0].x.toFixed(1)} ${(padT + plotH).toFixed(1)} Z`
      : '';
  const baseFpsPath = fpsCoords
    .map((p, i) => `${i === 0 ? 'M' : 'L'} ${p.x.toFixed(1)} ${p.yBase.toFixed(1)}`)
    .join(' ');
  const tempPath = fpsCoords
    .map((p, i) => `${i === 0 ? 'M' : 'L'} ${p.x.toFixed(1)} ${p.yTemp.toFixed(1)}`)
    .join(' ');

  return (
    <div className="glass-panel rounded-2xl p-4 sm:p-5 space-y-4">
      {/* Header & Tabs */}
      <div className="flex flex-col md:flex-row md:items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-1.5 bg-[#0B0F19]/80 p-1 rounded-xl border border-white/10">
          <button
            onClick={() => setActiveChartTab('vf')}
            data-htip="chart_tab_vf"
            className={`px-3 py-1.5 rounded-lg text-xs font-bold flex items-center gap-1.5 transition-all cursor-pointer whitespace-nowrap ${
              activeChartTab === 'vf'
                ? 'bg-[#2563EB] text-white shadow-sm'
                : 'text-slate-400 hover:text-slate-100'
            }`}
          >
            <Sliders className="w-3.5 h-3.5" />
            <span>Кривая частот и напряжения (V/F)</span>
          </button>
          <button
            onClick={() => setActiveChartTab('fps')}
            data-htip="chart_tab_fps"
            className={`px-3 py-1.5 rounded-lg text-xs font-bold flex items-center gap-1.5 transition-all cursor-pointer whitespace-nowrap ${
              activeChartTab === 'fps'
                ? 'bg-[#2563EB] text-white shadow-sm'
                : 'text-slate-400 hover:text-slate-100'
            }`}
          >
            <Activity className="w-3.5 h-3.5" />
            <span>Мониторинг FPS и температур</span>
          </button>
        </div>

        <div className="flex items-center gap-2 font-mono text-xs tabular-nums">
          <span
            data-htip="chart_fps_gain"
            className={`px-2.5 py-1 rounded-lg font-bold flex items-center gap-1.5 border ${
              telemetryHistory.length >= 2
                ? 'bg-[#10B981]/15 border-[#10B981]/30 text-[#10B981]'
                : 'bg-white/5 border-white/10 text-slate-400'
            }`}
          >
            <TrendingUp className="w-3.5 h-3.5" />
            <span>
              {telemetryHistory.length >= 2
                ? `Реальных замеров: ${telemetryHistory.length} (дельта ${fpsDelta >= 0 ? '+' : ''}${fpsDelta} FPS)`
                : 'Только реальные замеры (без симуляции)'}
            </span>
          </span>
        </div>
      </div>

      {activeChartTab === 'vf' ? (
        <div className="grid grid-cols-1 xl:grid-cols-12 gap-4 items-stretch">
          {/* Interactive V/F Curve Canvas (8 cols) */}
          <div className="xl:col-span-8 glass-subpanel rounded-xl p-3.5 flex flex-col justify-between space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] font-mono">
              <span className="text-slate-300">
                Кликните на точку напряжения, чтобы задать частоту ядра (МГц)
              </span>
              <span className="text-[#3B82F6] font-bold tabular-nums">
                Выбрано: {selectedPt.mv} мВ → {selectedPt.mhz} МГц
              </span>
            </div>

            <div className="w-full overflow-hidden" data-htip="chart_vf_svg">
              <svg viewBox={`0 0 ${svgW} ${svgH}`} className="w-full h-auto select-none">
                <defs>
                  <linearGradient id="vfAreaGrad" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0%" stopColor="#2563EB" stopOpacity="0.45" />
                    <stop offset="100%" stopColor="#2563EB" stopOpacity="0.02" />
                  </linearGradient>
                </defs>

                {/* Horizontal Grid Lines */}
                {[1500, 1900, 2300, 2700, 3100].map((mhzVal) => {
                  const y = padT + (1 - (mhzVal - minMhz) / (maxMhz - minMhz)) * plotH;
                  return (
                    <g key={mhzVal}>
                      <line
                        x1={padL}
                        y1={y}
                        x2={svgW - padR}
                        y2={y}
                        stroke="rgba(255,255,255,0.07)"
                        strokeDasharray="4 4"
                      />
                      <text
                        x={padL - 8}
                        y={y + 3}
                        textAnchor="end"
                        fill="#64748B"
                        fontSize="10"
                        fontFamily="JetBrains Mono, monospace"
                      >
                        {mhzVal}
                      </text>
                    </g>
                  );
                })}

                {/* Voltage Labels */}
                {vfCoords.map((pt) => (
                  <g key={pt.mv}>
                    <line
                      x1={pt.x}
                      y1={padT}
                      x2={pt.x}
                      y2={padT + plotH}
                      stroke="rgba(255,255,255,0.04)"
                    />
                    <text
                      x={pt.x}
                      y={svgH - 8}
                      textAnchor="middle"
                      fill={pt.i === selectedPointIdx ? '#10B981' : '#64748B'}
                      fontSize="10"
                      fontWeight={pt.i === selectedPointIdx ? '700' : '400'}
                      fontFamily="JetBrains Mono, monospace"
                    >
                      {pt.mv}mV
                    </text>
                  </g>
                ))}

                {/* Curve Fill & Stroke */}
                {vfAreaPath && <path d={vfAreaPath} fill="url(#vfAreaGrad)" />}
                {vfLinePath && (
                  <path
                    d={vfLinePath}
                    fill="none"
                    stroke="#2563EB"
                    strokeWidth="2.75"
                    strokeLinejoin="round"
                  />
                )}

                {/* Interactive Voltage Nodes */}
                {vfCoords.map((pt) => {
                  const isSel = pt.i === selectedPointIdx;
                  return (
                    <g
                      key={pt.mv}
                      onClick={() => setSelectedPointIdx(pt.i)}
                      className="cursor-pointer"
                    >
                      <circle
                        cx={pt.x}
                        cy={pt.y}
                        r={isSel ? 12 : 8}
                        fill="transparent"
                      />
                      <circle
                        cx={pt.x}
                        cy={pt.y}
                        r={isSel ? 6.5 : 4.5}
                        fill={isSel ? '#10B981' : '#2563EB'}
                        stroke="#FFFFFF"
                        strokeWidth={isSel ? 2 : 1.2}
                      />
                    </g>
                  );
                })}
              </svg>
            </div>
          </div>

          {/* Controls & Apply Panel (4 cols) */}
          <div className="xl:col-span-4 glass-subpanel rounded-xl p-4 flex flex-col justify-between space-y-4">
            <div className="space-y-3.5">
              {/* Selected Point Slider */}
              <div>
                <div className="flex items-center justify-between text-xs font-mono mb-1.5">
                  <span className="text-slate-300">Точка {selectedPt.mv} мВ</span>
                  <span className="text-[#10B981] font-bold tabular-nums">
                    {selectedPt.mhz} МГц
                  </span>
                </div>
                <input
                  type="range"
                  min={1400}
                  max={3100}
                  step={15}
                  value={selectedPt.mhz}
                  data-htip="slider_vf_point"
                  onChange={(e) =>
                    onUpdatePointMhz(selectedPointIdx, Number(e.target.value))
                  }
                  className="w-full accent-[#2563EB] cursor-pointer"
                />
              </div>

              {/* Core Offset Slider */}
              <div>
                <div className="flex items-center justify-between text-xs font-mono mb-1.5">
                  <span className="text-slate-300">Сдвиг Core Clock</span>
                  <span className="text-[#3B82F6] font-bold tabular-nums">
                    {coreOffsetMhz >= 0 ? `+${coreOffsetMhz}` : coreOffsetMhz} МГц
                  </span>
                </div>
                <input
                  type="range"
                  min={-120}
                  max={210}
                  step={15}
                  value={coreOffsetMhz}
                  data-htip="slider_core_offset"
                  onChange={(e) => onChangeCoreOffset(Number(e.target.value))}
                  className="w-full accent-[#2563EB] cursor-pointer"
                />
              </div>

              {/* Power Limit Slider */}
              <div>
                <div className="flex items-center justify-between text-xs font-mono mb-1.5">
                  <span className="text-slate-300">Power Limit (TDP)</span>
                  <span className="text-slate-100 font-bold tabular-nums">
                    {powerLimitPct}%
                  </span>
                </div>
                <input
                  type="range"
                  min={70}
                  max={115}
                  step={1}
                  value={powerLimitPct}
                  data-htip="slider_power_limit"
                  onChange={(e) => onChangePowerLimit(Number(e.target.value))}
                  className="w-full accent-[#2563EB] cursor-pointer"
                />
              </div>
            </div>

            <div className="flex items-center gap-2 pt-2 border-t border-white/10">
              <button
                onClick={onResetVfCurve}
                data-htip="btn_reset_vf"
                className="p-2.5 rounded-xl bg-white/5 hover:bg-white/10 text-slate-300 border border-white/10 cursor-pointer"
              >
                <RotateCcw className="w-4 h-4" />
              </button>
              <button
                onClick={onApplyVfCurve}
                data-htip="btn_apply_vf"
                className="flex-1 py-2.5 px-3 rounded-xl bg-[#10B981] hover:bg-emerald-400 text-slate-950 font-extrabold text-xs flex items-center justify-center gap-1.5 transition-all cursor-pointer shadow-lg shadow-[#10B981]/20"
              >
                <Check className="w-4 h-4" />
                <span>{vfApplied ? 'Кривая (V/F) применена' : 'Применить (V/F)'}</span>
              </button>
            </div>
          </div>
        </div>
      ) : (
        /* Real-Time FPS & Temperature Monitoring */
        <div className="glass-subpanel rounded-xl p-4 space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex flex-wrap items-center gap-4 text-xs font-mono tabular-nums">
              <span className="flex items-center gap-1.5 text-[#10B981] font-bold">
                <span className="w-2.5 h-2.5 rounded-full bg-[#10B981]" />
                <span>
                  Средний FPS:{' '}
                  {latestSample
                    ? fpsBoostActive
                      ? latestSample.fpsOptimized
                      : latestSample.fpsBaseline
                    : '--'}
                </span>
              </span>
              <span className="flex items-center gap-1.5 text-slate-300">
                <span className="w-2.5 h-2.5 rounded-full bg-slate-500" />
                <span>Стоковый FPS: {latestSample ? latestSample.fpsBaseline : '--'}</span>
              </span>
              <span className="flex items-center gap-1.5 text-[#3B82F6] font-bold">
                <span className="w-2.5 h-2.5 rounded-full bg-[#2563EB]" />
                <span>GPU Temp: {latestSample ? `${latestSample.gpuTemp}°C` : '--'}</span>
              </span>
            </div>

            <button
              onClick={() => onToggleFpsBoostPreview(!fpsBoostActive)}
              data-htip="btn_toggle_fps_preview"
              className={`px-3 py-1 rounded-lg text-xs font-bold border transition-all cursor-pointer ${
                fpsBoostActive
                  ? 'bg-[#10B981]/15 border-[#10B981]/40 text-[#10B981]'
                  : 'bg-white/5 border-white/10 text-slate-300'
              }`}
            >
              {fpsBoostActive ? 'Режим: BoostLab ВКЛ' : 'Режим: Сток (Без буста)'}
            </button>
          </div>

          {telemetryHistory.length < 2 ? (
            <div className="rounded-xl border border-dashed border-white/15 bg-[#0B0F19]/50 p-6 text-center space-y-2">
              <div className="text-sm font-bold text-slate-200">
                Реальная история FPS и температур пока пуста
              </div>
              <p className="text-xs text-slate-400 max-w-lg mx-auto leading-relaxed">
                Симуляция и искусственные синусоиды полностью отключены. Запустите{' '}
                <span className="text-emerald-300 font-semibold">Frame-Pacing тест</span> в
                разделе «Буст ПК» (или импортируйте WMI-отчёт с Windows) — график построится
                исключительно по вашим реальным замерам.
              </p>
            </div>
          ) : (
            <div className="w-full overflow-hidden" data-htip="chart_fps_svg">
              <svg viewBox={`0 0 ${svgW} ${svgH}`} className="w-full h-auto select-none">
                <defs>
                  <linearGradient id="fpsAreaGrad" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0%" stopColor="#10B981" stopOpacity="0.35" />
                    <stop offset="100%" stopColor="#10B981" stopOpacity="0.02" />
                  </linearGradient>
                </defs>

                {[150, 250, 350, 450].map((fpsMark) => {
                  if (fpsMark > maxFpsAxis) return null;
                  const y =
                    padT +
                    (1 - (fpsMark - minFpsAxis) / (maxFpsAxis - minFpsAxis)) * plotH;
                  return (
                    <g key={fpsMark}>
                      <line
                        x1={padL}
                        y1={y}
                        x2={svgW - padR}
                        y2={y}
                        stroke="rgba(255,255,255,0.07)"
                        strokeDasharray="4 4"
                      />
                      <text
                        x={padL - 8}
                        y={y + 3}
                        textAnchor="end"
                        fill="#64748B"
                        fontSize="10"
                        fontFamily="JetBrains Mono, monospace"
                      >
                        {fpsMark}
                      </text>
                    </g>
                  );
                })}

                {activeFpsArea && <path d={activeFpsArea} fill="url(#fpsAreaGrad)" />}
                {baseFpsPath && (
                  <path
                    d={baseFpsPath}
                    fill="none"
                    stroke="#64748B"
                    strokeWidth="1.5"
                    strokeDasharray="4 4"
                  />
                )}
                {tempPath && (
                  <path
                    d={tempPath}
                    fill="none"
                    stroke="#2563EB"
                    strokeWidth="2"
                    opacity={0.9}
                  />
                )}
                {activeFpsPath && (
                  <path
                    d={activeFpsPath}
                    fill="none"
                    stroke="#10B981"
                    strokeWidth="2.5"
                    strokeLinejoin="round"
                  />
                )}
              </svg>
            </div>
          )}
        </div>
      )}
    </div>
  );
};
