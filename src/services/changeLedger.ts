export interface ChangeLedgerEntry {
  id: string;
  timestamp: number;
  displayTime: string;
  area: 'pc' | 'cs2' | 'network' | 'all_in_one' | 'auto';
  setting: string;
  beforeValue: string;
  afterValue: string;
  reverted?: boolean;
}

const STORAGE_KEY = 'boostlab_change_ledger_v1';
const MAX_ENTRIES = 60;

export function loadChangeLedger(): ChangeLedgerEntry[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

export function recordChangeEntry(input: {
  area: ChangeLedgerEntry['area'];
  setting: string;
  beforeValue: string;
  afterValue: string;
  reverted?: boolean;
}): ChangeLedgerEntry[] {
  const now = new Date();
  const displayTime = now.toLocaleString('ru-RU', {
    day: '2-digit',
    month: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });

  const entry: ChangeLedgerEntry = {
    id: `${Date.now()}_${Math.random().toString(36).slice(2, 6)}`,
    timestamp: Date.now(),
    displayTime,
    area: input.area,
    setting: input.setting,
    beforeValue: input.beforeValue,
    afterValue: input.afterValue,
    reverted: Boolean(input.reverted),
  };

  const next = [...loadChangeLedger(), entry].slice(-MAX_ENTRIES);
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
  } catch {
    // ignore storage errors
  }
  return next;
}

export function clearChangeLedger(): ChangeLedgerEntry[] {
  try {
    localStorage.removeItem(STORAGE_KEY);
  } catch {
    // ignore
  }
  return [];
}
