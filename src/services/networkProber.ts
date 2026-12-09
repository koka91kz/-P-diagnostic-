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
