import { NetworkHealth, NetworkPingProbe } from '../types';

export async function runLiveJitterTest(
  onProgress?: (health: Partial<NetworkHealth>) => void
): Promise<NetworkHealth> {
  const totalProbes = 15;
  const probes: NetworkPingProbe[] = [];
  const serverLabel = 'Узел сервера (Real RTT)';
  let lostCount = 0;

  // Warm-up TLS/keep-alive handshake so Probe #1 isn't skewed by initial TCP setup
  try {
    await fetch(`/api/ping?warmup=${Date.now()}`, { cache: 'no-store' });
  } catch {
    // ignore warmup failure
  }

  for (let i = 0; i < totalProbes; i++) {
    const startTime = performance.now();
    let duration = 0;
    let lost = false;

    try {
      const controller = new AbortController();
      const timeoutId = setTimeout(() => controller.abort(), 1200);

      const resp = await fetch(`/api/ping?probe=${i + 1}&t=${Date.now()}`, {
        cache: 'no-store',
        signal: controller.signal,
      });

      clearTimeout(timeoutId);
      if (!resp.ok) {
        lost = true;
        lostCount++;
      } else {
        duration = performance.now() - startTime;
      }
    } catch {
      lost = true;
      lostCount++;
    }

    probes.push({
      id: i + 1,
      serverName: serverLabel,
      region: 'Direct HTTP RTT',
      latencyMs: lost ? 0 : Number(duration.toFixed(1)),
      lost,
      timestamp: Date.now(),
    });

    const validProbes = probes.filter((p) => !p.lost);
    const avg =
      validProbes.length > 0
        ? validProbes.reduce((acc, p) => acc + p.latencyMs, 0) / validProbes.length
        : 0;

    let jitter = 0;
    if (validProbes.length > 1) {
      const variance =
        validProbes.reduce((acc, p) => acc + Math.pow(p.latencyMs - avg, 2), 0) /
        validProbes.length;
      jitter = Math.sqrt(variance);
    }

    const lossPercent = (lostCount / (i + 1)) * 100;

    let rating: NetworkHealth['statusRating'] = 'optimal';
    if (validProbes.length === 0 || lossPercent > 2 || jitter > 8.0) {
      rating = 'critical';
    } else if (jitter > 3.5 || lossPercent > 0) {
      rating = 'moderate';
    }

    if (onProgress) {
      onProgress({
        isTesting: true,
        probesCompleted: i + 1,
        totalProbes,
        probes: [...probes],
        avgPing: Number(avg.toFixed(1)),
        jitter: Number(jitter.toFixed(2)),
        packetLossPercent: Number(lossPercent.toFixed(1)),
        statusRating: rating,
        selectedServer: serverLabel,
      });
    }

    await new Promise((r) => setTimeout(r, 70));
  }

  const validProbes = probes.filter((p) => !p.lost);
  const finalAvg =
    validProbes.length > 0
      ? validProbes.reduce((acc, p) => acc + p.latencyMs, 0) / validProbes.length
      : 0;

  const variance =
    validProbes.length > 1
      ? validProbes.reduce((acc, p) => acc + Math.pow(p.latencyMs - finalAvg, 2), 0) /
        validProbes.length
      : 0;
  const finalJitter = Math.sqrt(variance);
  const finalLoss = (lostCount / totalProbes) * 100;

  let finalRating: NetworkHealth['statusRating'] = 'optimal';
  if (validProbes.length === 0 || finalLoss > 2 || finalJitter > 8.0) {
    finalRating = 'critical';
  } else if (finalJitter > 3.5 || finalLoss > 0) {
    finalRating = 'moderate';
  }

  return {
    isTesting: false,
    probesCompleted: totalProbes,
    totalProbes,
    probes,
    avgPing: Number(finalAvg.toFixed(1)),
    jitter: Number(finalJitter.toFixed(2)),
    packetLossPercent: Number(finalLoss.toFixed(1)),
    statusRating: finalRating,
    selectedServer: serverLabel,
    errorMessage:
      validProbes.length === 0
        ? 'Нет связи с сервером /api/ping. Проверьте сетевое подключение.'
        : undefined,
  };
}

export async function runBufferbloatAndRelayTest(): Promise<import('../types').BufferbloatTestResult> {
  // 1. Real Valve SDR PoP relay probe via backend
  let relays: import('../types').ValveRelayPingItem[] = [];
  let recommendedMaxPing = 65;
  try {
    const relayResp = await fetch(`/api/network/valve-relays?t=${Date.now()}`, { cache: 'no-store' });
    if (relayResp.ok) {
      const data = await relayResp.json();
      if (Array.isArray(data.relays)) relays = data.relays;
      if (typeof data.recommendedMaxPing === 'number') recommendedMaxPing = data.recommendedMaxPing;
    }
  } catch {
    // offline or blocked
  }

  // 2. Idle RTT series (5 probes)
  const measureSeries = async (count: number) => {
    const times: number[] = [];
    for (let i = 0; i < count; i++) {
      const t0 = performance.now();
      try {
        const resp = await fetch(`/api/ping?bb=${i}_${Date.now()}`, { cache: 'no-store' });
        if (resp.ok) {
          times.push(performance.now() - t0);
        }
      } catch {
        // ignore failed probe
      }
      await new Promise((r) => setTimeout(r, 90));
    }
    return times;
  };

  const idleTimes = await measureSeries(5);
  const idlePingMs = idleTimes.length > 0
    ? Number((idleTimes.reduce((a, b) => a + b, 0) / idleTimes.length).toFixed(1))
    : 0;

  // 3. Loaded RTT series during concurrent download-probe stream
  const loadController = new AbortController();
  const loadPromise = fetch(`/api/network/download-probe?t=${Date.now()}`, {
    cache: 'no-store',
    signal: loadController.signal,
  })
    .then(async (r) => {
      if (!r.body) return;
      const reader = r.body.getReader();
      while (true) {
        const { done } = await reader.read();
        if (done) break;
      }
    })
    .catch(() => {
      // aborted intentionally
    });

  await new Promise((r) => setTimeout(r, 120));
  const loadedTimes = await measureSeries(6);
  loadController.abort();
  await loadPromise.catch(() => {});

  const loadedPingMs = loadedTimes.length > 0
    ? Number((loadedTimes.reduce((a, b) => a + b, 0) / loadedTimes.length).toFixed(1))
    : idlePingMs;
  const deltaMs = Number(Math.max(0, loadedPingMs - idlePingMs).toFixed(1));

  let grade: import('../types').BufferbloatTestResult['grade'] = 'N/A';
  let summary = 'Не удалось измерить задержку.';
  if (idlePingMs > 0) {
    if (deltaMs < 5) {
      grade = 'A+';
      summary = `Отлично (+${deltaMs} мс под нагрузкой): нулевой Bufferbloat, канал держит стабильный фрейм/пакеты.`;
    } else if (deltaMs < 15) {
      grade = 'A';
      summary = `Хорошо (+${deltaMs} мс под нагрузкой): слабая просадка при потоке, комфортно для Premier/FACEIT.`;
    } else if (deltaMs < 45) {
      grade = 'B';
      summary = `Умеренный Bufferbloat (+${deltaMs} мс): закрывайте торренты/браузеры перед игрой или включите SQM/QoS на роутере.`;
    } else {
      grade = 'C';
      summary = `Сильный Bufferbloat (+${deltaMs} мс под нагрузкой): фоновый трафик вызывает скачки пинга — включайте Anti-Lag Guard.`;
    }
  }

  return {
    idlePingMs,
    loadedPingMs,
    deltaMs,
    grade,
    summary,
    recommendedMaxPing,
    relays,
    testedAt: Date.now(),
  };
}

export async function runMtrToValveRelay(
  regionKey: string
): Promise<import('../types').MtrRouteReport> {
  const safeRegion = ['stockholm', 'frankfurt', 'vienna', 'helsinki', 'warsaw'].includes(regionKey)
    ? regionKey
    : 'frankfurt';

  const resp = await fetch(`/api/network/mtr?region=${encodeURIComponent(safeRegion)}`, {
    cache: 'no-store',
  });
  if (!resp.ok) {
    throw new Error(`HTTP ${resp.status}`);
  }
  return (await resp.json()) as import('../types').MtrRouteReport;
}
