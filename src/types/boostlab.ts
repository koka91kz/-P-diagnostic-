export interface GoogleUserAccount {
  id: string;
  name: string;
  email: string;
  avatarInitials: string;
  avatarColor: string;
  provider?: 'Google' | 'BoostLab';
  rememberMe?: boolean;
  rememberPassword?: boolean;
}

export interface BoundPcDevice {
  id: string;
  label: string;
  isLaptop: boolean;
  online: boolean;
  cpu: string;
  gpu: string;
  ram: string;
  baseCoreClockMhz: number;
  baseTempGpu: number;
  baseTempCpu: number;
  baseWatts: number;
  baseFreeRamGb: number;
  baseFps: number;
  isLiveLocal?: boolean;
}

export interface VfCurvePoint {
  mv: number;
  mhz: number;
}

export interface BoostLabProfile {
  id: string;
  name: string;
  subtitle: string;
  isCustom?: boolean;
  coreOffsetMhz: number;
  powerLimitPct: number;
  vfCurve: VfCurvePoint[];
  autoBoostEnabled: boolean;
  antiLagGuardEnabled: boolean;
  thermalProtection99: boolean;
  disableGameDvr: boolean;
  dnsPreset: 'cloudflare' | 'google' | 'auto';
}

export interface TelemetrySample {
  tick: number;
  fpsOptimized: number;
  fpsBaseline: number;
  low1Optimized: number;
  gpuTemp: number;
  cpuTemp: number;
}
