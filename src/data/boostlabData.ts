import { HardwareSpecs } from '../types';
import {
  BoostLabProfile,
  BoundPcDevice,
} from '../types/boostlab';

export function buildLocalBoundPc(specs: HardwareSpecs, liveFps?: number): BoundPcDevice {
  const isWmi = specs.source === 'windows_report';
  const ramLabel = specs.ramTotalGb
    ? `${specs.ramTotalGb} GB ${specs.ramType}${specs.ramSpeedMhz ? `-${specs.ramSpeedMhz}` : ''}`
    : specs.ramType || 'Определяется через WMI';

  return {
    id: isWmi ? 'pc_local_wmi' : 'pc_local_browser',
    label: isWmi
      ? specs.isLaptop
        ? 'Мой ноутбук (WMI)'
        : 'Мой ПК (WMI)'
      : 'Текущий ПК (браузер)',
    isLaptop: Boolean(specs.isLaptop),
    online: true,
    cpu: specs.cpu || `${specs.cpuCores} потоков (браузер)`,
    gpu: specs.gpu || 'Определяется через WebGL/WMI',
    ram: ramLabel,
    baseCoreClockMhz: null,
    baseTempGpu: null,
    baseTempCpu: typeof specs.cpuTempCelsius === 'number' && specs.cpuTempCelsius > 0 ? specs.cpuTempCelsius : null,
    baseWatts: null,
    baseFreeRamGb: typeof specs.ramFreeGb === 'number' && specs.ramFreeGb > 0 ? specs.ramFreeGb : null,
    baseFps: typeof liveFps === 'number' && liveFps > 0 ? liveFps : null,
    isLiveLocal: true,
  };
}

export const DEFAULT_BOOSTLAB_PROFILES: BoostLabProfile[] = [
  {
    id: 'esports',
    name: 'Киберспорт',
    subtitle: 'Мин. инпут-лаг · Стабильный 1% Low',
    coreOffsetMhz: 90,
    powerLimitPct: 105,
    vfCurve: [
      { mv: 750, mhz: 1620 },
      { mv: 800, mhz: 1920 },
      { mv: 850, mhz: 2220 },
      { mv: 900, mhz: 2520 },
      { mv: 950, mhz: 2745 },
      { mv: 1000, mhz: 2820 },
      { mv: 1050, mhz: 2835 },
      { mv: 1100, mhz: 2835 },
    ],
    autoBoostEnabled: true,
    antiLagGuardEnabled: true,
    thermalProtection99: false,
    disableGameDvr: true,
    dnsPreset: 'cloudflare',
  },
  {
    id: 'gaming_oc',
    name: 'Игровой (+OC)',
    subtitle: 'Макс. буст частот GPU/CPU',
    coreOffsetMhz: 145,
    powerLimitPct: 112,
    vfCurve: [
      { mv: 750, mhz: 1680 },
      { mv: 800, mhz: 1995 },
      { mv: 850, mhz: 2310 },
      { mv: 900, mhz: 2610 },
      { mv: 950, mhz: 2820 },
      { mv: 1000, mhz: 2910 },
      { mv: 1050, mhz: 2955 },
      { mv: 1100, mhz: 2970 },
    ],
    autoBoostEnabled: true,
    antiLagGuardEnabled: true,
    thermalProtection99: false,
    disableGameDvr: true,
    dnsPreset: 'cloudflare',
  },
  {
    id: 'silent',
    name: 'Тихий режим',
    subtitle: 'Андервольт · Минимум шума и °C',
    coreOffsetMhz: -35,
    powerLimitPct: 82,
    vfCurve: [
      { mv: 750, mhz: 1515 },
      { mv: 800, mhz: 1785 },
      { mv: 850, mhz: 2055 },
      { mv: 900, mhz: 2295 },
      { mv: 950, mhz: 2430 },
      { mv: 1000, mhz: 2460 },
      { mv: 1050, mhz: 2460 },
      { mv: 1100, mhz: 2460 },
    ],
    autoBoostEnabled: false,
    antiLagGuardEnabled: false,
    thermalProtection99: true,
    disableGameDvr: true,
    dnsPreset: 'auto',
  },
];

export type HardwareTier = 'Low-End' | 'Mid-Range' | 'High-End / Pro';

export function classifyHardwareTier(specs: HardwareSpecs): HardwareTier {
  const gpu = (specs.gpu || '').toUpperCase();
  const ram = specs.ramTotalGb ?? 16;
  const cores = specs.cpuCores || 6;
  const vramMatch = (specs.vram || '').match(/(\d+(?:\.\d+)?)/);
  const vramGb = vramMatch ? parseFloat(vramMatch[1]) : 8;

  const isHigh =
    gpu.includes('4070') ||
    gpu.includes('4080') ||
    gpu.includes('4090') ||
    gpu.includes('5070') ||
    gpu.includes('5080') ||
    gpu.includes('5090') ||
    gpu.includes('7800') ||
    gpu.includes('7900') ||
    gpu.includes('8800') ||
    gpu.includes('8900') ||
    (vramGb >= 12 && ram >= 24 && cores >= 8);

  if (isHigh) return 'High-End / Pro';

  const isLow =
    gpu.includes('UHD') ||
    gpu.includes('HD GRAPHICS') ||
    gpu.includes('IRIS') ||
    gpu.includes('VEGA') ||
    gpu.includes('GTX 7') ||
    gpu.includes('GTX 9') ||
    gpu.includes('GTX 1050') ||
    gpu.includes('GTX 1060') ||
    gpu.includes('GTX 1650') ||
    ram < 16 ||
    cores <= 4 ||
    (vramGb > 0 && vramGb <= 4 && !gpu.includes('RTX'));

  if (isLow) return 'Low-End';
  return 'Mid-Range';
}

export function buildCs2VideoTxt(
  specs: HardwareSpecs,
  overrideWidth?: number,
  overrideHeight?: number,
  proLabel?: string,
  mode: 'balanced' | 'max_fps' | 'low_end_pc' = 'balanced'
): {
  tier: HardwareTier;
  content: string;
} {
  const tier = classifyHardwareTier(specs);
  const gpu = (specs.gpu || '').toUpperCase();
  const isNvidia = gpu.includes('NVIDIA') || gpu.includes('RTX') || gpu.includes('GTX');

  const isLowEndMode = mode === 'low_end_pc';
  const isMaxFps = mode === 'max_fps';
  const csmQuality = isLowEndMode || isMaxFps || tier === 'Low-End' ? '0' : '1';
  const msaa = isLowEndMode || isMaxFps || tier === 'Low-End' ? '0' : '2';
  const textureStream = isLowEndMode ? '512' : isMaxFps || tier === 'Low-End' ? '1024' : '2048';
  const aoQual = '0';
  const lowLatency = '1';
  const w = overrideWidth && overrideWidth > 0 ? overrideWidth : isLowEndMode ? 1024 : isMaxFps ? 1280 : tier === 'High-End / Pro' ? 1920 : 1280;
  const h = overrideHeight && overrideHeight > 0 ? overrideHeight : isLowEndMode ? 768 : isMaxFps ? 960 : tier === 'High-End / Pro' ? 1080 : 960;
  const hz = specs.refreshRateHz && specs.refreshRateHz >= 60 ? specs.refreshRateHz : 144;
  void proLabel;

  const content = `"video.cfg"
{
\t"Version"\t\t"16"
\t"VendorID"\t\t"${isNvidia ? '4318' : '4098'}"
\t"setting.cpu_level"\t\t"${isLowEndMode || isMaxFps || tier === 'Low-End' ? '0' : '1'}"
\t"setting.gpu_level"\t\t"0"
\t"setting.mat_antialias"\t\t"0"
\t"setting.msaa_samples"\t\t"${msaa}"
\t"setting.r_csgo_cmaa_enable"\t\t"${!isLowEndMode && !isMaxFps && msaa === '0' ? '1' : '0'}"
\t"setting.csm_quality_level"\t\t"${csmQuality}"
\t"setting.shaderquality"\t\t"0"
\t"setting.particle_fallback_multiplier"\t\t"0"
\t"setting.r_texturefilteringquality"\t\t"${isLowEndMode || isMaxFps || tier === 'Low-End' ? '0' : '2'}"
\t"setting.r_aoproxy_enable"\t\t"${aoQual}"
\t"setting.r_low_latency"\t\t"${lowLatency}"
\t"setting.mat_vsync"\t\t"0"
\t"setting.fullscreen"\t\t"1"
\t"setting.nowindowborder"\t\t"0"
\t"setting.defaultres"\t\t"${w}"
\t"setting.defaultresheight"\t\t"${h}"
\t"setting.refreshrate_numerator"\t\t"${hz}"
\t"setting.refreshrate_denominator"\t\t"1"
\t"setting.r_texture_stream_max_resolution"\t\t"${textureStream}"
}
`;

  return { tier, content };
}
