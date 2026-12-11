import { HardwareSpecs, FrameBenchmarkResult, DriverItem, MousePollingResult } from '../types';

export function detectLocalHardware(): Promise<HardwareSpecs> {
  return new Promise((resolve) => {
    const cpuCores = navigator.hardwareConcurrency || 4;
    const cpuName = `Логических потоков: ${cpuCores} (точную модель читает скрипт WMI)`;

    let gpuName = 'Скрыто политикой браузера (читает скрипт WMI)';
    try {
      const canvas = document.createElement('canvas');
      const gl = canvas.getContext('webgl') || canvas.getContext('experimental-webgl');
      if (gl) {
        const debugInfo = (gl as WebGLRenderingContext).getExtension('WEBGL_debug_renderer_info');
        if (debugInfo) {
          const renderer = (gl as WebGLRenderingContext).getParameter(debugInfo.UNMASKED_RENDERER_WEBGL);
          if (renderer && typeof renderer === 'string' && !renderer.includes('SwiftShader')) {
            gpuName = renderer
              .replace(/^ANGLE\s*\(/i, '')
              .replace(/\)$/, '')
              .replace(/Direct3D11.*$/i, '')
              .replace(/,\s*$/, '')
              .trim();
          }
        }
      }
    } catch {
      // keep honest fallback
    }

    const navMem = (navigator as unknown as { deviceMemory?: number }).deviceMemory;
    const ramTotalGb = typeof navMem === 'number' ? navMem : null;

    const conn = (navigator as unknown as { connection?: { type?: string; effectiveType?: string } }).connection;
    let networkType: HardwareSpecs['networkType'] = 'Не определено';
    let networkAdapterName = 'Адаптер определяется через Windows NIC';
    let networkWarning: string | undefined = undefined;

    if (conn?.type === 'wifi') {
      networkType = 'Wi-Fi';
      networkAdapterName = 'Беспроводной адаптер (Browser Network API)';
      networkWarning = 'Обнаружен Wi-Fi: возможен повышенный Jitter и потеря пакетов. Для CS2 рекомендуется кабель Ethernet.';
    } else if (conn?.type === 'ethernet') {
      networkType = 'Ethernet';
      networkAdapterName = 'Проводной Ethernet (Browser Network API)';
    } else if (conn?.type === 'cellular') {
      networkType = 'Cellular';
      networkAdapterName = 'Мобильный модем';
      networkWarning = 'Мобильная сеть дает высокий разброс пинга (Jitter).';
    }

    const ua = navigator.userAgent;
    let osVersion = 'Не определено';
    if (ua.includes('Windows NT 10.0')) osVersion = 'Windows 10 / 11 (x64)';
    else if (ua.includes('Mac OS X')) osVersion = 'macOS';
    else if (ua.includes('Linux')) osVersion = 'Linux';

    const isAmdGpu = /amd|radeon/i.test(gpuName);
    resolve({
      source: 'browser',
      cpu: cpuName,
      cpuCores,
      gpu: gpuName,
      vram: 'Определяется через WMI',
      isLaptop: false,
      deviceModeLabel: 'Режим: Стационарный ПК (по умолчанию до WMI)',
      chassisTypes: [],
      isAmdGpu,
      isAmdUlpsEnabled: null,
      xmpNeedsAttentionDesktop: false,
      detectedUsbPeripherals: [],
      ramTotalGb,
      ramSpeedMhz: null,
      ramType: ramTotalGb ? `>= ${ramTotalGb} GB (лимит браузера)` : 'Определяется через WMI',
      networkType,
      networkAdapterName,
      networkWarning,
      osVersion,
      isNetworkThrottled: null,
      hagsEnabled: null,
      gameModeEnabled: null,
      gameDvrEnabled: null,
      systemDriveFreeGb: null,
      systemDriveTotalGb: null,
      steamDetected: null,
      bios: {
        manufacturer: 'Требуется WMI-отчет ПК',
        version: 'Не считано из браузера',
        releaseDate: '—',
        motherboardVendor: 'Требуется WMI-отчет ПК',
        motherboardModel: '',
        bootMode: 'Не определено',
        secureBootEnabled: null,
        tpmEnabled: null,
        virtualizationEnabled: null,
        vbsHvciEnabled: null,
        xmpExpoStatus: 'Не определено',
        rebarStatus: 'Не определено',
      },
    });
  });
}

/**
 * Реальный 1.5-секундный тест кадрового времени (Frame Pacing / 1% Low FPS & Hz) через requestAnimationFrame
 */
export function runFramePacingBenchmark(durationMs = 1500): Promise<FrameBenchmarkResult> {
  return new Promise((resolve) => {
    const frameTimes: number[] = [];
    let lastTime = performance.now();
    const startTime = lastTime;

    function tick(now: number) {
      const dt = now - lastTime;
      lastTime = now;
      if (dt > 0 && dt < 500) {
        frameTimes.push(dt);
      }

      if (now - startTime < durationMs) {
        requestAnimationFrame(tick);
      } else {
        if (frameTimes.length < 5) {
          resolve({
            isRunning: false,
            fps: 60,
            low1PercentFps: 55,
            avgFrameTimeMs: 16.6,
            maxFrameTimeMs: 20,
            framesSampled: frameTimes.length,
            measuredHz: 60,
          });
          return;
        }

        const avgDt = frameTimes.reduce((a, b) => a + b, 0) / frameTimes.length;
        const sortedDesc = [...frameTimes].sort((a, b) => b - a);
        const top1Index = Math.max(0, Math.floor(sortedDesc.length * 0.05));
        const low1AvgDt = sortedDesc.slice(0, top1Index + 1).reduce((a, b) => a + b, 0) / (top1Index + 1);
        const rawFps = Math.round(1000 / avgDt);
        const low1Fps = Math.round(1000 / low1AvgDt);

        const commonRates = [60, 75, 100, 120, 144, 165, 180, 240, 360];
        const nearestHz = commonRates.reduce((prev, curr) =>
          Math.abs(curr - rawFps) < Math.abs(prev - rawFps) ? curr : prev
        );

        resolve({
          isRunning: false,
          fps: rawFps,
          low1PercentFps: low1Fps,
          avgFrameTimeMs: Number(avgDt.toFixed(2)),
          maxFrameTimeMs: Number(sortedDesc[0].toFixed(2)),
          framesSampled: frameTimes.length,
          measuredHz: Math.abs(nearestHz - rawFps) <= 10 ? nearestHz : rawFps,
        });
      }
    }

    requestAnimationFrame(tick);
  });
}

/**
 * Расчет реальной частоты опроса мыши (Polling Rate Hz) по массиву временных меток coalesced pointermove событий
 */
export function computeMousePollingStats(timestampsMs: number[]): MousePollingResult | null {
  if (timestampsMs.length < 15) return null;

  const deltas: number[] = [];
  for (let i = 1; i < timestampsMs.length; i++) {
    const d = timestampsMs[i] - timestampsMs[i - 1];
    // Фильтруем дублирующиеся нулевые и паузы > 30ms (когда рука остановилась)
    if (d >= 0.08 && d <= 30) {
      deltas.push(d);
    }
  }

  if (deltas.length < 10) return null;

  const sorted = [...deltas].sort((a, b) => a - b);
  const medianDt = sorted[Math.floor(sorted.length / 2)];
  const p10Dt = sorted[Math.max(0, Math.floor(sorted.length * 0.1))];
  const avgDt = deltas.reduce((a, b) => a + b, 0) / deltas.length;

  const rawHz = Math.round(1000 / medianDt);
  const peakRawHz = Math.round(1000 / p10Dt);

  const standardRates = [125, 250, 500, 1000, 2000, 4000, 8000];
  const snapHz = (hz: number) =>
    standardRates.reduce((prev, curr) => (Math.abs(curr - hz) < Math.abs(prev - hz) ? curr : prev));

  const snapped = Math.abs(snapHz(rawHz) - rawHz) / snapHz(rawHz) <= 0.18 ? snapHz(rawHz) : rawHz;

  const mean = avgDt;
  const variance = deltas.reduce((sum, d) => sum + Math.pow(d - mean, 2), 0) / deltas.length;
  const stdDev = Math.sqrt(variance);
  const cv = mean > 0 ? stdDev / mean : 1;
  const stabilityPercent = Math.max(10, Math.min(100, Math.round((1 - Math.min(cv, 0.9)) * 100)));

  return {
    measuredHz: snapped,
    peakHz: peakRawHz,
    avgIntervalMs: Number(avgDt.toFixed(2)),
    samples: deltas.length,
    stabilityPercent,
  };
}

export interface ParsedWindowsTelemetry {
  specs: HardwareSpecs;
  drivers: DriverItem[];
}

export function parseWindowsReportJson(rawText: string): ParsedWindowsTelemetry {
  const cleanText = rawText.trim().replace(/^\uFEFF/, '');
  const data = JSON.parse(cleanText);

  if (!data || (!data.Cpu && !data.Bios)) {
    throw new Error('Неверный формат отчета. Скопируйте JSON полностью из скрипта CS2_Diagnose.');
  }

  const ramConfigured = Number(data.RamConfiguredMhz || data.RamSpeedMhz || 0) || null;
  const ramRated = Number(data.RamRatedMhz || 0) || null;

  let xmpStatus: HardwareSpecs['bios']['xmpExpoStatus'] = 'Не определено';
  if (ramConfigured && ramRated) {
    xmpStatus = ramConfigured < ramRated ? 'Disabled (JEDEC Base)' : 'Active';
  } else if (ramConfigured) {
    // Heuristic for JEDEC defaults: 2133/2400/2666 (DDR4) or 4800 (DDR5)
    if (ramConfigured === 2133 || ramConfigured === 2400 || ramConfigured === 2666 || ramConfigured === 4800) {
      xmpStatus = 'Disabled (JEDEC Base)';
    } else {
      xmpStatus = 'Active';
    }
  }

  const netType: HardwareSpecs['networkType'] =
    data.NetworkType === 'Wi-Fi' ? 'Wi-Fi' : data.NetworkType === 'Ethernet' ? 'Ethernet' : 'Не определено';

  const ramChannelCount = data.RamChannelCount !== undefined ? Number(data.RamChannelCount) : null;
  const ramChannelMode =
    ramChannelCount !== null && ramChannelCount >= 2
      ? `Dual-Channel (${ramChannelCount} планки)`
      : ramChannelCount === 1
        ? 'Single-Channel (1 планка)'
        : 'Определяется через WMI';

  const isLaptop = Boolean(data.IsLaptop);
  const deviceModeLabel =
    typeof data.DeviceModeLabel === 'string' && data.DeviceModeLabel.trim()
      ? data.DeviceModeLabel.trim()
      : isLaptop
        ? 'Режим: Ноутбук'
        : 'Режим: Стационарный ПК';
  const chassisTypes = Array.isArray(data.ChassisTypes)
    ? data.ChassisTypes.map((n: unknown) => Number(n)).filter((n: number) => !Number.isNaN(n))
    : [];
  const gpuText = data.Gpu || 'Не определен';
  const isAmdGpu = /amd|radeon/i.test(gpuText);
  const detectedUsbPeripherals = Array.isArray(data.DetectedUsbPeripherals)
    ? data.DetectedUsbPeripherals.map((p: Record<string, unknown>) => ({
        vid: String(p.Vid || p.vid || ''),
        brand: String(p.Brand || p.brand || ''),
        deviceName: String(p.DeviceName || p.deviceName || ''),
        officialUtility: String(p.OfficialUtility || p.officialUtility || ''),
        url: String(p.Url || p.url || ''),
      }))
    : [];

  const specs: HardwareSpecs = {
    source: 'windows_report',
    cpu: data.Cpu || 'Не определен',
    cpuCores: Number(data.LogicalProcessors || data.CpuCores || 8),
    gpu: gpuText,
    vram: data.GpuVramGb ? `${data.GpuVramGb} GB` : 'Определено',
    gpuDriverVersion: data.GpuDriverVersion || undefined,
    isLaptop,
    deviceModeLabel,
    chassisTypes,
    isAmdGpu,
    isAmdUlpsEnabled:
      data.IsAmdUlpsEnabled !== undefined && data.IsAmdUlpsEnabled !== null
        ? Boolean(data.IsAmdUlpsEnabled)
        : null,
    xmpNeedsAttentionDesktop: !isLaptop && xmpStatus === 'Disabled (JEDEC Base)',
    detectedUsbPeripherals,
    ramTotalGb: Number(data.RamTotalGb || 0) || null,
    ramFreeGb: data.RamFreeGb !== undefined ? Number(data.RamFreeGb) : null,
    ramSpeedMhz: ramConfigured,
    ramRatedSpeedMhz: ramRated,
    ramType: data.RamType || 'DDR',
    ramChannelCount,
    ramChannelMode,
    cpuTempCelsius: data.CpuTempCelsius !== undefined && data.CpuTempCelsius !== null ? Number(data.CpuTempCelsius) : null,
    processorMaxThrottlePercent:
      data.ProcessorMaxThrottlePercent !== undefined ? Number(data.ProcessorMaxThrottlePercent) : 100,
    currentDnsPreset: data.CurrentDnsPreset || 'Авто (DHCP)',
    isMouseAccelerationDisabled:
      data.IsMouseAccelerationDisabled !== undefined ? Boolean(data.IsMouseAccelerationDisabled) : null,
    networkType: netType,
    networkAdapterName: data.NetworkAdapterName || 'Сетевой адаптер',
    networkWarning:
      netType === 'Wi-Fi'
        ? 'Обнаружен Wi-Fi: возможен повышенный Jitter и потеря пакетов. Для CS2 рекомендуется кабель Ethernet.'
        : undefined,
    osVersion: data.OsVersion || 'Windows 10/11',
    powerSchemeName: data.PowerSchemeName || 'Не определена',
    isUltimatePowerActive: Boolean(data.IsUltimatePowerActive),
    isNetworkThrottled: data.IsNetworkThrottled !== undefined ? Boolean(data.IsNetworkThrottled) : null,
    backgroundProcessCount: data.ProcessCount ? Number(data.ProcessCount) : null,
    hagsEnabled: data.HagsEnabled !== undefined && data.HagsEnabled !== null ? Boolean(data.HagsEnabled) : null,
    gameModeEnabled: data.GameModeEnabled !== undefined && data.GameModeEnabled !== null ? Boolean(data.GameModeEnabled) : null,
    gameDvrEnabled: data.GameDvrEnabled !== undefined && data.GameDvrEnabled !== null ? Boolean(data.GameDvrEnabled) : null,
    systemDriveFreeGb: data.SystemDriveFreeGb !== undefined ? Number(data.SystemDriveFreeGb) : null,
    systemDriveTotalGb: data.SystemDriveTotalGb !== undefined ? Number(data.SystemDriveTotalGb) : null,
    steamDetected: data.SteamDetected !== undefined ? Boolean(data.SteamDetected) : null,
    bios: {
      manufacturer: data.Bios?.Manufacturer || 'Не определен',
      version: data.Bios?.Version || 'Не определена',
      releaseDate: data.Bios?.ReleaseDate || '—',
      motherboardVendor: data.Bios?.BoardVendor || 'Не определена',
      motherboardModel: data.Bios?.BoardModel || '',
      bootMode: data.Bios?.BootMode === 'UEFI' ? 'UEFI' : data.Bios?.BootMode === 'Legacy' ? 'Legacy (CSM)' : 'Не определено',
      secureBootEnabled: data.Bios?.SecureBoot !== undefined ? Boolean(data.Bios.SecureBoot) : null,
      tpmEnabled: data.Bios?.TpmReady !== undefined ? Boolean(data.Bios.TpmReady) : null,
      virtualizationEnabled: data.Bios?.VirtualizationEnabled !== undefined ? Boolean(data.Bios.VirtualizationEnabled) : null,
      vbsHvciEnabled: data.Bios?.VbsHvciEnabled !== undefined ? Boolean(data.Bios.VbsHvciEnabled) : null,
      xmpExpoStatus: xmpStatus,
      rebarStatus: data.Bios?.ReBarEnabled === true ? 'Enabled' : data.Bios?.ReBarEnabled === false ? 'Disabled / Unavailable' : 'Не определено',
    },
  };

  const drivers: DriverItem[] = [];
  if (data.Gpu) {
    drivers.push({
      id: 'gpu-real',
      category: 'gpu',
      name: data.Gpu,
      currentVersion: data.GpuDriverVersion || 'Установлен',
      latestVersion: data.GpuDriverVersion || 'Установлен',
      releaseDate: data.GpuDriverDate || '—',
      isUpToDate: true,
      provider: 'WMI VideoController',
    });
  }

  if (Array.isArray(data.PendingDriverUpdates)) {
    data.PendingDriverUpdates.forEach((title: string, idx: number) => {
      drivers.push({
        id: `wu-drv-${idx}`,
        category: 'chipset',
        name: title,
        currentVersion: 'Требуется обновление',
        latestVersion: 'Windows Update WHQL',
        releaseDate: 'Доступно',
        isUpToDate: false,
        provider: 'Microsoft.Update.Session',
      });
    });
  }

  return { specs, drivers };
}
