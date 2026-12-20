import express from 'express';
import dotenv from 'dotenv';
import net from 'net';
import path from 'path';
import { execFile } from 'child_process';
import { fileURLToPath } from 'url';
import { GoogleGenAI, Type } from '@google/genai';
import { buildAllInOneInstallerCmd } from './src/data/optimizationScript.js';
import { CSHARP_PROJECT_FILES } from './src/data/csharpProjectFiles.js';

dotenv.config();

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

const app = express();
const PORT = process.env.PORT || 3000;

app.use(express.json());

// Initialize Gemini SDK with telemetry header
const ai = new GoogleGenAI({
  apiKey: process.env.GEMINI_API_KEY,
  httpOptions: {
    headers: {
      'User-Agent': 'aistudio-build',
    },
  },
});

// Free-tier model chain with automatic failover when tokens/quota (429/503) run out
const GEMINI_MODEL_CHAIN = [
  'gemini-4-hydrogen',
  'gemini-3.8-flash',
  'gemini-3.5-flash-lite',
  'gemini-flash-latest',
];

async function generateContentWithFallback(
  params: Omit<Parameters<typeof ai.models.generateContent>[0], 'model'>
) {
  let lastError: unknown = null;
  for (const model of GEMINI_MODEL_CHAIN) {
    try {
      const response = await ai.models.generateContent({ ...params, model });
      return { response, usedModel: model };
    } catch (err: unknown) {
      lastError = err;
      const msg = String((err as { message?: string })?.message || err || '');
      const status = (err as { status?: number })?.status;
      const isQuotaOrTransient =
        status === 429 ||
        status === 503 ||
        status === 500 ||
        status === 404 ||
        /429|503|quota|resource_exhausted|rate|limit|unavailable|not found/i.test(msg);
      if (!isQuotaOrTransient) {
        throw err;
      }
      console.warn(`[AI Failover] Model ${model} failed (${msg.slice(0, 120)}), switching to next...`);
    }
  }
  throw lastError;
}

let cachedSetupCmd: string | null = null;

// GET /api/download/setup — Direct HTTP file download for phones and desktop browsers
app.get('/api/download/setup', (req, res) => {
  const rawRepo = typeof req.query.repo === 'string' ? req.query.repo.trim() : '';
  const validRepo = /^[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+$/.test(rawRepo) ? rawRepo : '';

  let payloadCmd: string;
  if (validRepo) {
    payloadCmd = buildAllInOneInstallerCmd(
      CSHARP_PROJECT_FILES.map((f) => ({ path: f.path, code: f.code })),
      undefined,
      validRepo
    );
  } else {
    if (!cachedSetupCmd) {
      cachedSetupCmd = buildAllInOneInstallerCmd(
        CSHARP_PROJECT_FILES.map((f) => ({ path: f.path, code: f.code }))
      );
    }
    payloadCmd = cachedSetupCmd;
  }

  res.setHeader('Content-Type', 'application/octet-stream');
  res.setHeader('Content-Disposition', 'attachment; filename="CS2CompReady_Setup.cmd"');
  res.setHeader('Cache-Control', 'no-store');
  res.status(200).send(Buffer.from(payloadCmd, 'utf-8'));
});

// GET /api/ping — Zero-overhead RTT probe for real Jitter & Packet Loss measurement
app.get('/api/ping', (_req, res) => {
  res.setHeader('Cache-Control', 'no-store, no-cache, must-revalidate, proxy-revalidate');
  res.setHeader('Pragma', 'no-cache');
  res.setHeader('Expires', '0');
  res.status(200).json({ ts: Date.now() });
});

// GET /api/network/download-probe — Streams ~6 MB chunk for genuine concurrent Bufferbloat RTT measurement
app.get('/api/network/download-probe', (req, res) => {
  res.setHeader('Content-Type', 'application/octet-stream');
  res.setHeader('Cache-Control', 'no-store, no-cache, must-revalidate');
  const chunk = Buffer.alloc(256 * 1024, 0x42);
  let sent = 0;
  const maxChunks = 24; // ~6 MB
  let closed = false;
  req.on('close', () => {
    closed = true;
  });

  const pushNext = () => {
    if (closed || sent >= maxChunks) {
      if (!closed) res.end();
      return;
    }
    sent++;
    const canContinue = res.write(chunk);
    if (canContinue) {
      setImmediate(pushNext);
    } else {
      res.once('drain', pushNext);
    }
  };
  pushNext();
});

const VALVE_SDR_RELAYS = [
  { key: 'stockholm', regionName: 'Stockholm (SE)', host: '162.254.199.181' },
  { key: 'frankfurt', regionName: 'Frankfurt (DE)', host: '162.254.197.180' },
  { key: 'vienna', regionName: 'Vienna (AT)', host: '146.66.155.1' },
  { key: 'helsinki', regionName: 'Helsinki (FI)', host: '185.25.181.1' },
  { key: 'warsaw', regionName: 'Warsaw (PL)', host: '155.133.248.34' },
];

const VALVE_SDR_RELAY_MAP = new Map(VALVE_SDR_RELAYS.map((r) => [r.key, r]));

function measureTcpRtt(host: string, port = 27015, timeoutMs = 950): Promise<{ pingMs: number | null; status: 'ok' | 'timeout' | 'unreachable' }> {
  return new Promise((resolve) => {
    const start = process.hrtime.bigint();
    const socket = net.createConnection({ host, port });
    let settled = false;

    const finish = (pingMs: number | null, status: 'ok' | 'timeout' | 'unreachable') => {
      if (settled) return;
      settled = true;
      socket.destroy();
      resolve({ pingMs, status });
    };

    socket.setTimeout(timeoutMs);
    socket.on('connect', () => {
      const ms = Number(process.hrtime.bigint() - start) / 1_000_000;
      finish(Number(ms.toFixed(1)), 'ok');
    });
    socket.on('error', (err: NodeJS.ErrnoException) => {
      const ms = Number(process.hrtime.bigint() - start) / 1_000_000;
      if (err.code === 'ECONNREFUSED' || err.code === 'ECONNRESET') {
        // TCP RST arrived cleanly from remote host/router -> genuine RTT measured
        finish(Number(ms.toFixed(1)), 'ok');
      } else {
        finish(null, 'unreachable');
      }
    });
    socket.on('timeout', () => {
      finish(null, 'timeout');
    });
  });
}

// GET /api/network/valve-relays — Real non-mock TCP RTT probes to Valve SDR PoPs
app.get('/api/network/valve-relays', async (_req, res) => {
  res.setHeader('Cache-Control', 'no-store');
  const results = await Promise.all(
    VALVE_SDR_RELAYS.map(async (relay) => {
      const probe = await measureTcpRtt(relay.host, 27015, 950);
      return {
        regionName: relay.regionName,
        host: relay.host,
        pingMs: probe.pingMs,
        status: probe.status,
      };
    })
  );
  results.sort((a, b) => (a.pingMs ?? 9999) - (b.pingMs ?? 9999));
  const best = results.find((r) => typeof r.pingMs === 'number');
  const recommendedMaxPing = best && best.pingMs !== null
    ? Math.max(40, Math.min(150, Math.ceil(best.pingMs + 20)))
    : 65;

  res.status(200).json({ relays: results, recommendedMaxPing });
});

function runTracerouteSafe(host: string): Promise<string | null> {
  return new Promise((resolve) => {
    execFile(
      'traceroute',
      ['-n', '-w', '1', '-q', '2', '-m', '12', host],
      { timeout: 10000, maxBuffer: 256 * 1024 },
      (err, stdout) => {
        if (err && !stdout) {
          resolve(null);
          return;
        }
        resolve(stdout || null);
      }
    );
  });
}

// GET /api/network/mtr?region=stockholm|frankfurt|vienna|helsinki|warsaw
// Strictly allowlisted hosts (zero raw user input passed to any command)
app.get('/api/network/mtr', async (req, res) => {
  res.setHeader('Cache-Control', 'no-store');
  const rawRegion = typeof req.query.region === 'string' ? req.query.region.trim().toLowerCase() : 'frankfurt';
  const target = VALVE_SDR_RELAY_MAP.get(rawRegion) || VALVE_SDR_RELAY_MAP.get('frankfurt')!;

  const traceOut = await runTracerouteSafe(target.host);
  if (traceOut) {
    const hops: Array<{
      hop: number;
      host: string;
      lossPercent: number;
      avgMs: number | null;
      maxMs: number | null;
      status: 'ok' | 'warn' | 'loss' | 'timeout';
    }> = [];

    const lines = traceOut.split(/\r?\n/).slice(1);
    for (const line of lines) {
      const m = line.trim().match(/^(\d+)\s+(.*)$/);
      if (!m) continue;
      const hopNum = Number(m[1]);
      const rest = m[2];
      const ipMatch = rest.match(/(\d{1,3}(?:\.\d{1,3}){3})/);
      const host = ipMatch ? ipMatch[1] : '*';
      const rtts = [...rest.matchAll(/(\d+(?:\.\d+)?)\s*ms/g)].map((x) => Number(x[1]));
      const stars = (rest.match(/(?:^|\s)\*(?=\s|$)/g) || []).length;
      const totalProbes = rtts.length + stars;
      const lossPercent = totalProbes > 0 ? Math.round((stars / totalProbes) * 100) : 100;
      const avgMs = rtts.length > 0 ? Number((rtts.reduce((a, b) => a + b, 0) / rtts.length).toFixed(1)) : null;
      const maxMs = rtts.length > 0 ? Number(Math.max(...rtts).toFixed(1)) : null;
      const status =
        rtts.length === 0
          ? 'timeout'
          : lossPercent >= 25
            ? 'loss'
            : (maxMs ?? 0) > 120
              ? 'warn'
              : 'ok';
      hops.push({ hop: hopNum, host, lossPercent, avgMs, maxMs, status });
    }

    if (hops.length > 0) {
      const hop1 = hops.find((h) => h.hop === 1);
      const laterLoss = hops.find((h) => h.hop >= 2 && (h.lossPercent >= 25 || (h.maxMs ?? 0) > 150) && h.host !== '*');
      let suspectScope: 'local' | 'isp' | 'clean' | 'unavailable' = 'clean';
      let verdict = `Маршрут до ${target.regionName} чистый: критических потерь на узлах не обнаружено.`;
      if (hop1 && (hop1.lossPercent >= 25 || (hop1.avgMs ?? 0) > 25)) {
        suspectScope = 'local';
        verdict = `Подозрение на локальную сеть / роутер (узел #1: ${hop1.avgMs ?? '—'} ms, потери ${hop1.lossPercent}%). Проверьте кабель Ethernet / Wi-Fi.`;
      } else if (laterLoss) {
        suspectScope = 'isp';
        verdict = `Проблема на магистрали провайдера (узел #${laterLoss.hop} ${laterLoss.host}: пик ${laterLoss.maxMs ?? '—'} ms, потери ${laterLoss.lossPercent}%).`;
      }
      res.status(200).json({
        regionKey: target.key,
        regionName: target.regionName,
        targetHost: target.host,
        hops,
        verdict,
        suspectScope,
        source: 'traceroute',
        testedAt: Date.now(),
      });
      return;
    }
  }

  // Honest fallback when container lacks raw ICMP / traceroute binary
  const samples: number[] = [];
  let lost = 0;
  for (let i = 0; i < 3; i++) {
    const probe = await measureTcpRtt(target.host, 27015, 950);
    if (probe.pingMs !== null) {
      samples.push(probe.pingMs);
    } else {
      lost++;
    }
  }
  const lossPercent = Math.round((lost / 3) * 100);
  const avgMs = samples.length > 0 ? Number((samples.reduce((a, b) => a + b, 0) / samples.length).toFixed(1)) : null;
  const maxMs = samples.length > 0 ? Number(Math.max(...samples).toFixed(1)) : null;

  res.status(200).json({
    regionKey: target.key,
    regionName: target.regionName,
    targetHost: target.host,
    hops: [
      {
        hop: 1,
        host: target.host,
        lossPercent,
        avgMs,
        maxMs,
        status: samples.length === 0 ? 'timeout' : lossPercent > 0 ? 'loss' : (maxMs ?? 0) > 120 ? 'warn' : 'ok',
      },
    ],
    verdict:
      samples.length === 0
        ? `Среда браузера не пропускает ICMP traceroute, и TCP ${target.host}:27015 не ответил. Полный MTR по узлам (TTL 1..14) доступен локально в CS2CompReady.exe на Windows.`
        : `Показан прямой TCP-замер до ${target.regionName} (${avgMs} ms, потери ${lossPercent}%). Для пошаговой диагностики роутер→провайдер (TTL 1..14) запустите MTR в Windows-версии (.exe).`,
    suspectScope: samples.length === 0 ? 'unavailable' : lossPercent > 0 ? 'isp' : 'clean',
    source: 'tcp_fallback',
    testedAt: Date.now(),
  });
});

// POST /api/ai/analyze-system
app.post('/api/ai/analyze-system', async (req, res) => {
  try {
    const { userGrantedAccess, specs, network, isOptimized, customQuery, frameBenchmark, mousePolling } = req.body;

    // Strict Permission Gate: Verify that user explicitly granted read-only telemetry access
    if (!userGrantedAccess) {
      return res.status(403).json({
        error: 'PERMISSION_REQUIRED',
        message: 'Доступ к телеметрии ПК не предоставлен. Включите разрешение на анализ в интерфейсе.',
      });
    }

    if (!process.env.GEMINI_API_KEY) {
      return res.status(500).json({
        error: 'API_KEY_MISSING',
        message: 'GEMINI_API_KEY не обнаружен в окружении сервера.',
      });
    }

    const systemPrompt = `Ты — Senior Windows System & Network Engineer (ИИ-эксперт по оптимизации соревновательного CS2 в CS2 CompReady Engine v1.5).
ТВОИ ГЛАВНЫЕ ПРИНЦИПЫ:
1. SAFE-BY-DESIGN & READ-ONLY: Ты работаешь ИСКЛЮЧИТЕЛЬНО в режиме чтения. Ты НЕ МОЖЕШЬ ничего удалять, отключать защитник Windows или менять напряжения. Любое изменение требует явного подтверждения пользователя.
2. АДАПТИВНОСТЬ ПК / НОУТБУК: Учитывай форм-фактор (${specs?.isLaptop ? 'Ноутбук: контроль перегрева 99% PROCTHROTTLEMAX при >= 90°C' : 'Стационарный ПК: схема Максимальная производительность 100%, XMP/EXPO, кабель монитора в дискретной GPU'}).
3. СТРОГИЕ ОГРАНИЧЕНИЯ CS2 SOURCE 2: НИКОГДА не рекомендуй устаревшие параметры запуска -high и -threads (они вызывают микрофризы). Для параметров запуска Steam используй только -console -nojoy +exec autoexec.cfg (опционально +fps_max). Не выдумывай фейковые прогнозы FPS.`;

    const bios = specs?.bios || {};
    const userPrompt = `Вот реальная телеметрия ПК и BIOS пользователя (источник: ${specs?.source || 'Browser API'}, доступ разрешен пользователем):
Конфигурация железа:
- Форм-фактор (WMI ChassisTypes): ${specs?.deviceModeLabel || (specs?.isLaptop ? 'Ноутбук' : 'Стационарный ПК')}
- Процессор: ${specs?.cpu || 'Не указан'} (${specs?.cpuCores || 'N/A'} логических потоков, темп: ${specs?.cpuTempCelsius ? `${specs.cpuTempCelsius}°C` : 'N/A'})
- Видеокарта: ${specs?.gpu || 'Не указана'} (VRAM: ${specs?.vram || 'Не определено'}, драйвер: ${specs?.gpuDriverVersion || 'N/A'})
- ОЗУ: ${specs?.ramTotalGb ? `${specs.ramTotalGb} GB` : 'Не определено (в браузере ограничено)'} ${specs?.ramType || ''} ${specs?.ramSpeedMhz ? `текущая частота ${specs.ramSpeedMhz} MHz` : ''} ${specs?.ramRatedSpeedMhz ? `(паспортная ${specs.ramRatedSpeedMhz} MHz)` : ''} ${specs?.ramFreeGb ? `(свободно ${specs.ramFreeGb} GB)` : ''}
- Частота обновления экрана (реальный тест): ${specs?.refreshRateHz ? `${specs.refreshRateHz} Hz` : 'Не измерена'}
- Частота опроса мыши (реальный тест): ${mousePolling ? `${mousePolling.measuredHz} Hz (стабильность ${mousePolling.stabilityPercent}%)` : 'Не измерена'}
- Схема электропитания Windows: ${specs?.powerSchemeName || 'Не проверена'}
- Сетевой троттлинг Windows (NetworkThrottlingIndex): ${specs?.isNetworkThrottled === true ? 'Включен (ограничивает пакеты)' : specs?.isNetworkThrottled === false ? 'Отключен' : 'Не проверен'}
- Игровые параметры Windows: HAGS=${specs?.hagsEnabled === true ? 'Вкл' : specs?.hagsEnabled === false ? 'Выкл' : 'N/A'}, GameMode=${specs?.gameModeEnabled === true ? 'Вкл' : specs?.gameModeEnabled === false ? 'Выкл' : 'N/A'}, GameDVR=${specs?.gameDvrEnabled === true ? 'ВКЛЮЧЕН (фоновая запись крадет FPS)' : specs?.gameDvrEnabled === false ? 'Отключен' : 'N/A'}
- Свободно на системном диске C: ${specs?.systemDriveFreeGb ? `${specs.systemDriveFreeGb} GB из ${specs.systemDriveTotalGb || '?'} GB` : 'N/A'}
- Сеть: ${specs?.networkType || 'Неизвестно'} (${specs?.networkAdapterName || 'Сетевой адаптер'})
- ОС: ${specs?.osVersion || 'Windows'}

Данные BIOS / UEFI (SMBIOS + материнская плата):
- Материнская плата: ${bios.motherboardVendor || 'Не определено'} ${bios.motherboardModel || ''}
- Версия BIOS и вендор: ${bios.manufacturer || 'Не определено'} / ${bios.version || 'Не определено'} (дата: ${bios.releaseDate || 'N/A'})
- Режим загрузки (Boot Mode): ${bios.bootMode || 'Не определено'}
- XMP / EXPO / DOCP профиль памяти: ${bios.xmpExpoStatus || 'Не определено'}
- Secure Boot (нужен для FACEIT AC): ${bios.secureBootEnabled === true ? 'Включен' : bios.secureBootEnabled === false ? 'Отключен' : 'Не определено'}
- TPM 2.0: ${bios.tpmEnabled === true ? 'Активен' : bios.tpmEnabled === false ? 'Отключен' : 'Не определено'}
- Аппаратная виртуализация (SVM / VT-x): ${bios.virtualizationEnabled === true ? 'Включена' : bios.virtualizationEnabled === false ? 'Отключена' : 'Не определено'}
- VBS / HVCI (Целостность памяти Windows): ${bios.vbsHvciEnabled === true ? 'Включена (может снижать FPS на 5-10%)' : bios.vbsHvciEnabled === false ? 'Отключена' : 'Не определено'}
- Resizable BAR (Above 4G Decoding): ${bios.rebarStatus || 'Не определено'}

Реальный замер сети (15 зондов):
- Средний пинг: ${network?.avgPing ?? 'Не измерен'} ms
- Jitter (разброс задержки): ±${network?.jitter ?? 'Не измерен'} ms
- Потеря пакетов: ${network?.packetLossPercent ?? 0}%
${frameBenchmark ? `- Реальный Frame-Time тест: ${frameBenchmark.fps} FPS, 1% Low: ${frameBenchmark.low1PercentFps} FPS, Max Spike: ${frameBenchmark.maxFrameTimeMs} ms` : ''}
- Статус оптимизации: ${isOptimized ? 'Применены' : 'Не применены'}

${customQuery ? `Вопрос пользователя: "${customQuery}"` : ''}

ЗАДАЧА:
1. Дай честную инженерную оценку системы БЕЗ выдумывания несуществующих проблем. Если какие-то поля в браузере еще не считаны ("Не определено"), честно укажи это и предложи запустить скрипт диагностики Windows для чтения SMBIOS/WMI.
2. Обязательно проведи разбор BIOS и сформируй ПОПУНКТНУЮ инструкцию (biosRecommendations): что именно проверить и включить/выключить в BIOS (XMP/EXPO, Resizable BAR / Above 4G Decoding, Secure Boot, Global C-States / PBO / Intel Turbo, SVM/VT-x, HPET), указывая точные названия разделов меню именно под обнаруженного производителя материнской платы (${bios.motherboardVendor || 'ASUS / MSI / GIGABYTE / ASRock'}).`;

    const { response, usedModel } = await generateContentWithFallback({
      contents: userPrompt,
      config: {
        systemInstruction: systemPrompt,
        responseMimeType: 'application/json',
        responseSchema: {
          type: Type.OBJECT,
          properties: {
            overallVerdict: {
              type: Type.STRING,
              description: 'Краткое резюме готовности ПК к CS2 (1-2 предложения)',
            },
            readinessScoreAI: {
              type: Type.INTEGER,
              description: 'Оценка готовности системы от 0 до 100',
            },
            biosSummary: {
              type: Type.STRING,
              description: 'Краткий вывод по текущему состоянию BIOS, XMP/EXPO, UEFI и ReBAR',
            },
            biosRecommendations: {
              type: Type.ARRAY,
              description: 'Попунктный чек-лист настроек BIOS для повышения FPS, 1% Low и стабильности в CS2',
              items: {
                type: Type.OBJECT,
                properties: {
                  stepNumber: { type: Type.INTEGER },
                  settingName: { type: Type.STRING },
                  currentDetectedState: { type: Type.STRING },
                  recommendedAction: { type: Type.STRING },
                  biosMenuPath: { type: Type.STRING },
                  cs2Impact: { type: Type.STRING },
                  priority: { type: Type.STRING, description: 'critical, recommended, optional' },
                },
                required: ['stepNumber', 'settingName', 'currentDetectedState', 'recommendedAction', 'biosMenuPath', 'cs2Impact', 'priority'],
              },
            },
            bottlenecks: {
              type: Type.ARRAY,
              items: {
                type: Type.OBJECT,
                properties: {
                  component: { type: Type.STRING },
                  issue: { type: Type.STRING },
                  impactOnCS2: { type: Type.STRING },
                  severity: { type: Type.STRING, description: 'low, medium, high' },
                },
                required: ['component', 'issue', 'impactOnCS2', 'severity'],
              },
            },
            actionableRecommendations: {
              type: Type.ARRAY,
              items: {
                type: Type.OBJECT,
                properties: {
                  id: { type: Type.STRING },
                  title: { type: Type.STRING },
                  category: { type: Type.STRING },
                  safeDescription: { type: Type.STRING },
                  exactCommandOrAction: { type: Type.STRING },
                  riskLevel: { type: Type.STRING, description: 'safe' },
                  expectedBenefit: { type: Type.STRING },
                  requiresUserConfirmation: { type: Type.BOOLEAN },
                },
                required: ['id', 'title', 'category', 'safeDescription', 'exactCommandOrAction', 'expectedBenefit', 'requiresUserConfirmation'],
              },
            },
            cs2RecommendedLaunchArgs: {
              type: Type.STRING,
              description: 'Безопасные параметры запуска CS2 в Steam без -high и -threads, например: -console -nojoy +exec autoexec.cfg',
            },
            safetyDisclaimer: {
              type: Type.STRING,
              description: 'Напоминание о политике безопасности: ИИ ничего не удаляет и не меняет без вашего разрешения.',
            },
          },
          required: [
            'overallVerdict',
            'readinessScoreAI',
            'biosSummary',
            'biosRecommendations',
            'bottlenecks',
            'actionableRecommendations',
            'cs2RecommendedLaunchArgs',
            'safetyDisclaimer',
          ],
        },
      },
    });

    const parsed = JSON.parse(response.text || '{}');
    return res.json({ success: true, model: usedModel, data: parsed });
  } catch (error: unknown) {
    const err = error as Error;
    console.error('Gemini System Analysis Error:', err);
    return res.status(500).json({
      error: 'AI_ANALYSIS_FAILED',
      message: err?.message || 'Не удалось выполнить анализ ИИ.',
    });
  }
});

// POST /api/ai/chat
app.post('/api/ai/chat', async (req, res) => {
  try {
    const { message, userGrantedAccess, specs, history } = req.body;

    if (!process.env.GEMINI_API_KEY) {
      return res.status(500).json({
        error: 'API_KEY_MISSING',
        message: 'GEMINI_API_KEY не настроен.',
      });
    }

    const systemInstruction = `Ты — бесплатный Senior Windows & Network AI-инженер в приложении CS2 CompReady.
Пользователь ${userGrantedAccess ? 'ПРЕДОСТАВИЛ' : 'НЕ ПРЕДОСТАВИЛ'} доступ к чтению телеметрии своего ПК и BIOS.
Если доступ не предоставлен, отвечай на вопросы в общем ключе и напомни, что для точного диагноза можно включить доступ.
ПРАВИЛА БЕЗОПАСНОСТИ:
- Ты НИКОГДА ничего не удаляешь на компьютере и не перепрошиваешь BIOS.
- Ты даешь четкие попунктные инструкции по Windows и BIOS.
- Отвечай по делу, на русском языке, технически грамотно и без воды.`;

    const contents = [];
    if (userGrantedAccess && specs) {
      const b = specs.bios || {};
      contents.push({
        role: 'user',
        parts: [{ text: `Контекст моего ПК и BIOS: CPU ${specs.cpu}, GPU ${specs.gpu}, RAM ${specs.ramTotalGb || 'N/A'}GB (${specs.ramSpeedMhz || 'N/A'}MHz), Плата ${b.motherboardVendor || ''} ${b.motherboardModel || ''}, BIOS ${b.version || 'N/A'}, XMP/EXPO: ${b.xmpExpoStatus || 'N/A'}, Boot: ${b.bootMode || 'N/A'}, SecureBoot: ${b.secureBootEnabled}, Сеть ${specs.networkType}.` }],
      });
      contents.push({
        role: 'model',
        parts: [{ text: 'Принято. Я проанализировал параметры вашего ПК в режиме безопасного чтения. Чем могу помочь?' }],
      });
    }

    if (Array.isArray(history)) {
      for (const h of history) {
        contents.push({
          role: h.role === 'user' ? 'user' : 'model',
          parts: [{ text: h.text }],
        });
      }
    }

    contents.push({
      role: 'user',
      parts: [{ text: message }],
    });

    const { response, usedModel } = await generateContentWithFallback({
      contents,
      config: {
        systemInstruction,
      },
    });

    return res.json({
      success: true,
      model: usedModel,
      reply: response.text,
    });
  } catch (error: unknown) {
    const err = error as Error;
    console.error('Gemini Chat Error:', err);
    return res.status(500).json({
      error: 'AI_CHAT_FAILED',
      message: err?.message || 'Ошибка чата с ИИ.',
    });
  }
});

// In development, hook Vite middleware
if (process.env.NODE_ENV !== 'production') {
  const { createServer: createViteServer } = await import('vite');
  const vite = await createViteServer({
    server: { middlewareMode: true },
    appType: 'spa',
  });
  app.use(vite.middlewares);
} else {
  // In production, serve static dist files
  app.use(express.static(path.resolve(__dirname, 'dist')));
  app.get('*', (_req, res) => {
    res.sendFile(path.resolve(__dirname, 'dist/index.html'));
  });
}

app.listen(PORT, () => {
  console.log(`[CS2 CompReady Server] Server listening on port ${PORT}`);
});
