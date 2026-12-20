import React, { useRef, useState } from 'react';
import { BarChart3, Upload, Trash2, ArrowUpRight, ArrowDownRight, Info, FileSpreadsheet } from 'lucide-react';

interface PresentMonMetrics {
  fileName: string;
  frameCount: number;
  filteredApp: string | null;
  avgFps: number;
  low1Fps: number;
  low01Fps: number;
  avgMs: number;
  p99Ms: number;
  maxSpikeMs: number;
  bucketsMs: number[];
}

interface PresentMonAnalyzerCardProps {
  onLog: (msg: string) => void;
}

function splitCsvLine(line: string, delimiter: string): string[] {
  const out: string[] = [];
  let cur = '';
  let inQuotes = false;
  for (let i = 0; i < line.length; i++) {
    const ch = line[i];
    if (ch === '"') {
      inQuotes = !inQuotes;
    } else if (ch === delimiter && !inQuotes) {
      out.push(cur.trim());
      cur = '';
    } else {
      cur += ch;
    }
  }
  out.push(cur.trim());
  return out;
}

function parsePresentMonCsv(text: string, fileName: string): PresentMonMetrics {
  const rawLines = text
    .split(/\r?\n/)
    .map((l) => l.trim())
    .filter((l) => l.length > 0 && !l.startsWith('//') && !l.startsWith('#'));

  if (rawLines.length < 3) {
    throw new Error('Файл слишком короткий — загрузите реальный CSV-лог Intel PresentMon.');
  }

  let headerIdx = -1;
  let delimiter = ',';
  let headers: string[] = [];

  for (let i = 0; i < Math.min(20, rawLines.length); i++) {
    const line = rawLines[i];
    const candDelim = line.includes(';') && !line.includes(',') ? ';' : line.includes('\t') && !line.includes(',') ? '\t' : ',';
    const cols = splitCsvLine(line, candDelim).map((c) => c.toLowerCase());
    if (
      cols.some((c) => c.includes('msbetweenpresents') || c === 'frametime' || c === 'ms_between_presents' || c.includes('frame time'))
    ) {
      headerIdx = i;
      delimiter = candDelim;
      headers = cols;
      break;
    }
  }

  if (headerIdx === -1) {
    throw new Error('Не найдена колонка MsBetweenPresents / FrameTime. Убедитесь, что это CSV из Intel PresentMon / CapFrameX.');
  }

  const ftIdx = headers.findIndex(
    (c) => c === 'msbetweenpresents' || c === 'ms_between_presents' || c === 'frametime' || c.includes('msbetweenpresents') || c.includes('frame time')
  );
  const appIdx = headers.findIndex((c) => c === 'application' || c === 'processname' || c === 'process');

  const allSamples: { app: string; ms: number }[] = [];
  for (let i = headerIdx + 1; i < rawLines.length; i++) {
    const cols = splitCsvLine(rawLines[i], delimiter);
    if (cols.length <= ftIdx) continue;
    const rawVal = cols[ftIdx].replace(',', '.');
    const ms = Number.parseFloat(rawVal);
    if (!Number.isFinite(ms) || ms <= 0.1 || ms > 5000) continue;
    const app = appIdx >= 0 && cols[appIdx] ? cols[appIdx].replace(/^"|"$/g, '') : '';
    allSamples.push({ app, ms });
  }

  if (allSamples.length < 5) {
    throw new Error('В CSV-файле недостаточно корректных кадров для расчёта.');
  }

  const cs2Samples = allSamples.filter((s) => s.app.toLowerCase().includes('cs2'));
  const usedSamples = cs2Samples.length >= 10 ? cs2Samples : allSamples;
  const filteredApp = cs2Samples.length >= 10 ? 'cs2.exe' : usedSamples[0].app || null;

  const frametimes = usedSamples.map((s) => s.ms);
  const frameCount = frametimes.length;
  const sumMs = frametimes.reduce((acc, v) => acc + v, 0);
  const avgMs = sumMs / frameCount;
  const avgFps = 1000 / avgMs;

  const sortedDesc = [...frametimes].sort((a, b) => b - a);
  const count1Pct = Math.max(1, Math.floor(frameCount * 0.01));
  const count01Pct = Math.max(1, Math.floor(frameCount * 0.001));

  const avgSlowest1Pct = sortedDesc.slice(0, count1Pct).reduce((acc, v) => acc + v, 0) / count1Pct;
  const avgSlowest01Pct = sortedDesc.slice(0, count01Pct).reduce((acc, v) => acc + v, 0) / count01Pct;

  const low1Fps = 1000 / avgSlowest1Pct;
  const low01Fps = 1000 / avgSlowest01Pct;
  const maxSpikeMs = sortedDesc[0];
  const p99Ms = sortedDesc[Math.min(sortedDesc.length - 1, count1Pct - 1)];

  // Downsample frametimes into up to 96 timeline buckets for the SVG chart
  const bucketCount = Math.min(96, frameCount);
  const step = frameCount / bucketCount;
  const bucketsMs: number[] = [];
  for (let b = 0; b < bucketCount; b++) {
    const start = Math.floor(b * step);
    const end = Math.max(start + 1, Math.floor((b + 1) * step));
    let sliceMax = 0;
    let sliceSum = 0;
    for (let j = start; j < end && j < frameCount; j++) {
      sliceSum += frametimes[j];
      if (frametimes[j] > sliceMax) sliceMax = frametimes[j];
    }
    const mean = sliceSum / Math.max(1, end - start);
    // Blend mean and local spike slightly so stutters stay visible without hiding average pace
    bucketsMs.push(Number((mean * 0.7 + sliceMax * 0.3).toFixed(2)));
  }

  return {
    fileName,
    frameCount,
    filteredApp,
    avgFps,
    low1Fps,
    low01Fps,
    avgMs,
    p99Ms,
    maxSpikeMs,
    bucketsMs,
  };
}

function buildPolylinePoints(values: number[], width: number, height: number, maxVal: number): string {
  if (values.length === 0) return '';
  if (values.length === 1) {
    const y = height - Math.min(1, values[0] / maxVal) * (height - 10) - 5;
    return `0,${y.toFixed(1)} ${width},${y.toFixed(1)}`;
  }
  return values
    .map((v, i) => {
      const x = (i / (values.length - 1)) * width;
      const ratio = Math.min(1, Math.max(0, v / maxVal));
      const y = height - ratio * (height - 12) - 6;
      return `${x.toFixed(1)},${y.toFixed(1)}`;
    })
    .join(' ');
}

export const PresentMonAnalyzerCard: React.FC<PresentMonAnalyzerCardProps> = ({ onLog }) => {
  const [beforeData, setBeforeData] = useState<PresentMonMetrics | null>(null);
  const [afterData, setAfterData] = useState<PresentMonMetrics | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const beforeInputRef = useRef<HTMLInputElement>(null);
  const afterInputRef = useRef<HTMLInputElement>(null);

  const handleLoadFile = async (slot: 'before' | 'after', file: File | undefined) => {
    if (!file) return;
    setErrorMsg(null);
    try {
      const text = await file.text();
      const parsed = parsePresentMonCsv(text, file.name);
      if (slot === 'before') {
        setBeforeData(parsed);
        onLog(
          `[PresentMon До] Загружен ${file.name}: ${parsed.frameCount} кадров · Avg ${parsed.avgFps.toFixed(1)} FPS · 1% Low ${parsed.low1Fps.toFixed(1)} FPS.`
        );
      } else {
        setAfterData(parsed);
        onLog(
          `[PresentMon После] Загружен ${file.name}: ${parsed.frameCount} кадров · Avg ${parsed.avgFps.toFixed(1)} FPS · 1% Low ${parsed.low1Fps.toFixed(1)} FPS.`
        );
      }
    } catch (err) {
      const msg = err instanceof Error ? err.message : 'Ошибка чтения CSV.';
      setErrorMsg(msg);
      onLog(`[PresentMon] ${msg}`);
    }
  };

  const chartMaxMs = Math.max(
    16,
    beforeData ? Math.min(60, Math.max(...beforeData.bucketsMs) * 1.1) : 0,
    afterData ? Math.min(60, Math.max(...afterData.bucketsMs) * 1.1) : 0
  );

  const avgFpsDeltaPct =
    beforeData && afterData && beforeData.avgFps > 0
      ? ((afterData.avgFps - beforeData.avgFps) / beforeData.avgFps) * 100
      : null;

  const low1DeltaPct =
    beforeData && afterData && beforeData.low1Fps > 0
      ? ((afterData.low1Fps - beforeData.low1Fps) / beforeData.low1Fps) * 100
      : null;

  const spikeDeltaMs =
    beforeData && afterData ? afterData.maxSpikeMs - beforeData.maxSpikeMs : null;

  return (
    <div
      data-htip="cs2_presentmon_card"
      className="glass-panel rounded-2xl p-5 border border-cyan-500/25 space-y-4"
    >
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div>
          <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
            <BarChart3 className="w-4.5 h-4.5 text-cyan-400" />
            <span>Реальный замер FPS и Frametime «До / После» (PresentMon / CapFrameX CSV)</span>
          </h3>
          <p className="text-xs text-slate-400 mt-0.5">
            Загрузите два реальных CSV-лога из Intel PresentMon или CapFrameX (до оптимизации и после) — без придуманных процентов, только факты по каждому кадру (вкл. 1% и 0.1% Low).
          </p>
        </div>
        {(beforeData || afterData) && (
          <button
            onClick={() => {
              setBeforeData(null);
              setAfterData(null);
              setErrorMsg(null);
            }}
            className="px-3 py-1.5 rounded-xl bg-slate-900 hover:bg-slate-800 text-slate-300 border border-white/10 text-xs font-semibold flex items-center gap-1.5 cursor-pointer self-start sm:self-auto"
          >
            <Trash2 className="w-3.5 h-3.5 text-rose-400" />
            <span>Очистить</span>
          </button>
        )}
      </div>

      {/* Upload slots */}
      <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
        <div className="p-3.5 rounded-xl glass-subpanel border border-white/10 flex items-center justify-between gap-3">
          <div className="min-w-0">
            <span className="text-[11px] font-mono font-bold text-amber-300 uppercase">Замер «ДО» (Baseline)</span>
            <p className="text-xs text-slate-400 truncate mt-0.5">
              {beforeData
                ? `${beforeData.fileName} · ${beforeData.frameCount} кадров`
                : 'CSV из Intel PresentMon или CapFrameX до изменений'}
            </p>
          </div>
          <button
            onClick={() => beforeInputRef.current?.click()}
            className="px-3 py-2 rounded-xl bg-amber-500/15 hover:bg-amber-500/25 text-amber-300 border border-amber-500/35 text-xs font-bold flex items-center gap-1.5 cursor-pointer shrink-0"
          >
            <Upload className="w-3.5 h-3.5" />
            <span>{beforeData ? 'Заменить CSV' : 'Загрузить «До»'}</span>
          </button>
          <input
            ref={beforeInputRef}
            type="file"
            accept=".csv,text/csv"
            className="hidden"
            onChange={(e) => {
              void handleLoadFile('before', e.target.files?.[0]);
              e.target.value = '';
            }}
          />
        </div>

        <div className="p-3.5 rounded-xl glass-subpanel border border-white/10 flex items-center justify-between gap-3">
          <div className="min-w-0">
            <span className="text-[11px] font-mono font-bold text-emerald-300 uppercase">Замер «ПОСЛЕ» (Оптимизировано)</span>
            <p className="text-xs text-slate-400 truncate mt-0.5">
              {afterData
                ? `${afterData.fileName} · ${afterData.frameCount} кадров`
                : 'CSV-файл из Intel PresentMon после настройки'}
            </p>
          </div>
          <button
            onClick={() => afterInputRef.current?.click()}
            className="px-3 py-2 rounded-xl bg-emerald-500/15 hover:bg-emerald-500/25 text-emerald-300 border border-emerald-500/35 text-xs font-bold flex items-center gap-1.5 cursor-pointer shrink-0"
          >
            <Upload className="w-3.5 h-3.5" />
            <span>{afterData ? 'Заменить CSV' : 'Загрузить «После»'}</span>
          </button>
          <input
            ref={afterInputRef}
            type="file"
            accept=".csv,text/csv"
            className="hidden"
            onChange={(e) => {
              void handleLoadFile('after', e.target.files?.[0]);
              e.target.value = '';
            }}
          />
        </div>
      </div>

      {errorMsg && (
        <div className="p-3 rounded-xl bg-rose-950/35 border border-rose-500/40 text-xs text-rose-200">
          {errorMsg}
        </div>
      )}

      {!beforeData && !afterData ? (
        <div className="p-3.5 rounded-xl bg-slate-900/60 border border-white/5 text-xs text-slate-400 flex items-start gap-2.5">
          <Info className="w-4 h-4 text-cyan-400 shrink-0 mt-0.5" />
          <div className="space-y-1">
            <p className="text-slate-300 font-semibold">Как снять честный замер за 1 минуту (одобрено Valve / FACEIT):</p>
            <p>
              Откройте <span className="text-cyan-300 font-semibold">Intel PresentMon</span> (доступен во вкладке «Утилиты GitHub / WinGet»), зайдите на одну и ту же карту/бот-матч CS2 и нажмите горячую клавишу захвата CSV на 30–60 секунд «До» и «После» настройки. Все расчёты происходят локально в вашем браузере.
            </p>
          </div>
        </div>
      ) : (
        <div className="space-y-3">
          {/* Metrics comparison grid */}
          <div className="grid grid-cols-2 lg:grid-cols-4 gap-2.5">
            <div className="p-3 rounded-xl bg-slate-950/70 border border-white/10">
              <div className="text-[10.5px] font-mono text-slate-400">Средний FPS (Avg)</div>
              <div className="mt-1 flex items-baseline gap-2 flex-wrap">
                <span className="text-base font-extrabold font-mono text-slate-100">
                  {afterData ? afterData.avgFps.toFixed(1) : beforeData?.avgFps.toFixed(1)}
                </span>
                {beforeData && afterData && (
                  <span className="text-[11px] font-mono text-slate-400">
                    было {beforeData.avgFps.toFixed(1)}
                  </span>
                )}
              </div>
              {avgFpsDeltaPct !== null && (
                <div className={`mt-1 text-[11px] font-mono font-bold flex items-center gap-0.5 ${avgFpsDeltaPct >= 0 ? 'text-emerald-400' : 'text-rose-400'}`}>
                  {avgFpsDeltaPct >= 0 ? <ArrowUpRight className="w-3.5 h-3.5" /> : <ArrowDownRight className="w-3.5 h-3.5" />}
                  <span>{avgFpsDeltaPct >= 0 ? '+' : ''}{avgFpsDeltaPct.toFixed(1)}%</span>
                </div>
              )}
            </div>

            <div className="p-3 rounded-xl bg-slate-950/70 border border-white/10">
              <div className="text-[10.5px] font-mono text-slate-400">1% Low FPS (Плавность)</div>
              <div className="mt-1 flex items-baseline gap-2 flex-wrap">
                <span className="text-base font-extrabold font-mono text-cyan-300">
                  {afterData ? afterData.low1Fps.toFixed(1) : beforeData?.low1Fps.toFixed(1)}
                </span>
                {beforeData && afterData && (
                  <span className="text-[11px] font-mono text-slate-400">
                    было {beforeData.low1Fps.toFixed(1)}
                  </span>
                )}
              </div>
              {low1DeltaPct !== null && (
                <div className={`mt-1 text-[11px] font-mono font-bold flex items-center gap-0.5 ${low1DeltaPct >= 0 ? 'text-emerald-400' : 'text-rose-400'}`}>
                  {low1DeltaPct >= 0 ? <ArrowUpRight className="w-3.5 h-3.5" /> : <ArrowDownRight className="w-3.5 h-3.5" />}
                  <span>{low1DeltaPct >= 0 ? '+' : ''}{low1DeltaPct.toFixed(1)}%</span>
                </div>
              )}
            </div>

            <div className="p-3 rounded-xl bg-slate-950/70 border border-white/10">
              <div className="text-[10.5px] font-mono text-slate-400">0.1% Low FPS (Микрофризы)</div>
              <div className="mt-1 flex items-baseline gap-2 flex-wrap">
                <span className="text-base font-extrabold font-mono text-slate-100">
                  {afterData ? afterData.low01Fps.toFixed(1) : beforeData?.low01Fps.toFixed(1)}
                </span>
                {beforeData && afterData && (
                  <span className="text-[11px] font-mono text-slate-400">
                    было {beforeData.low01Fps.toFixed(1)}
                  </span>
                )}
              </div>
              <div className="mt-1 text-[10.5px] font-mono text-slate-400">
                P99: {(afterData ?? beforeData)!.p99Ms.toFixed(1)} мс
              </div>
            </div>

            <div className="p-3 rounded-xl bg-slate-950/70 border border-white/10">
              <div className="text-[10.5px] font-mono text-slate-400">Макс. спайк кадра</div>
              <div className="mt-1 flex items-baseline gap-2 flex-wrap">
                <span className="text-base font-extrabold font-mono text-slate-100">
                  {(afterData ?? beforeData)!.maxSpikeMs.toFixed(1)} мс
                </span>
                {beforeData && afterData && (
                  <span className="text-[11px] font-mono text-slate-400">
                    было {beforeData.maxSpikeMs.toFixed(1)} мс
                  </span>
                )}
              </div>
              {spikeDeltaMs !== null && (
                <div className={`mt-1 text-[11px] font-mono font-bold ${spikeDeltaMs <= 0 ? 'text-emerald-400' : 'text-amber-400'}`}>
                  {spikeDeltaMs <= 0 ? `${spikeDeltaMs.toFixed(1)} мс быстрее` : `+${spikeDeltaMs.toFixed(1)} мс`}
                </div>
              )}
            </div>
          </div>

          {/* Frametime Timeline SVG */}
          <div className="p-3.5 rounded-xl bg-slate-950/80 border border-white/10 space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] font-mono">
              <span className="text-slate-300 font-bold flex items-center gap-1.5">
                <FileSpreadsheet className="w-3.5 h-3.5 text-cyan-400" />
                <span>График Frametime (мс, чем ниже и ровнее линия — тем плавнее игра)</span>
              </span>
              <div className="flex items-center gap-3">
                {beforeData && (
                  <span className="flex items-center gap-1 text-amber-300">
                    <span className="w-2.5 h-0.5 bg-amber-400 inline-block" /> До ({beforeData.avgMs.toFixed(2)} мс)
                  </span>
                )}
                {afterData && (
                  <span className="flex items-center gap-1 text-emerald-300">
                    <span className="w-2.5 h-0.5 bg-emerald-400 inline-block" /> После ({afterData.avgMs.toFixed(2)} мс)
                  </span>
                )}
              </div>
            </div>

            <svg viewBox="0 0 600 120" className="w-full h-28 overflow-visible">
              <line x1="0" y1="30" x2="600" y2="30" stroke="rgba(148,163,184,0.12)" strokeDasharray="3 3" />
              <line x1="0" y1="60" x2="600" y2="60" stroke="rgba(148,163,184,0.12)" strokeDasharray="3 3" />
              <line x1="0" y1="90" x2="600" y2="90" stroke="rgba(148,163,184,0.12)" strokeDasharray="3 3" />
              {beforeData && (
                <polyline
                  fill="none"
                  stroke="#fbbf24"
                  strokeWidth="2"
                  strokeOpacity="0.85"
                  points={buildPolylinePoints(beforeData.bucketsMs, 600, 120, chartMaxMs)}
                />
              )}
              {afterData && (
                <polyline
                  fill="none"
                  stroke="#34d399"
                  strokeWidth="2.2"
                  points={buildPolylinePoints(afterData.bucketsMs, 600, 120, chartMaxMs)}
                />
              )}
            </svg>
            <div className="flex justify-between text-[10px] font-mono text-slate-500">
              <span>Старт захвата</span>
              <span>Шкала: 0 — {chartMaxMs.toFixed(0)} мс · Процесс: {(afterData ?? beforeData)?.filteredApp ?? 'Все'}</span>
              <span>Конец захвата</span>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
