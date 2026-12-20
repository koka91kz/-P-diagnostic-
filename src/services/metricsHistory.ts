export interface MetricsHistoryEntry {
  id: string;
  timestamp: number;
  displayTime: string;
  label: string;
  pingMs: number;
  jitterMs: number;
  bufferbloatGrade?: string;
  bufferbloatDeltaMs?: number;
  freeRamGb?: number;
  fps?: number;
  low1PercentFps?: number;
  readinessScore: number;
}

const STORAGE_KEY = 'boostlab_metrics_history_v1';
const MAX_ENTRIES = 30;

export function loadMetricsHistory(): MetricsHistoryEntry[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

export function recordMetricsSnapshot(
  input: Omit<MetricsHistoryEntry, 'id' | 'timestamp' | 'displayTime'>
): MetricsHistoryEntry[] {
  const now = new Date();
  const displayTime = now.toLocaleString('ru-RU', {
    day: '2-digit',
    month: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });

  const entry: MetricsHistoryEntry = {
    ...input,
    id: `${Date.now()}_${Math.random().toString(36).slice(2, 6)}`,
    timestamp: Date.now(),
    displayTime,
  };

  const prev = loadMetricsHistory();
  const next = [...prev, entry].slice(-MAX_ENTRIES);
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
  } catch {
    // ignore storage errors
  }
  return next;
}

export function clearMetricsHistory(): MetricsHistoryEntry[] {
  try {
    localStorage.removeItem(STORAGE_KEY);
  } catch {
    // ignore
  }
  return [];
}
