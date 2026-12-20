export interface BiosInfo {
  manufacturer: string;
  version: string;
  releaseDate: string;
  motherboardVendor: string;
  motherboardModel: string;
  bootMode: 'UEFI' | 'Legacy (CSM)' | 'Не определено';
  secureBootEnabled?: boolean | null;
  tpmEnabled?: boolean | null;
  virtualizationEnabled?: boolean | null;
  vbsHvciEnabled?: boolean | null;
  xmpExpoStatus: 'Active' | 'Disabled (JEDEC Base)' | 'Не определено';
  rebarStatus?: 'Enabled' | 'Disabled / Unavailable' | 'Не определено';
}

export interface DetectedUsbPeripheral {
  vid: string;
  brand: string;
  deviceName: string;
  officialUtility: string;
  url: string;
}

export interface HardwareSpecs {
  source: 'browser' | 'windows_report';
  cpu: string;
  cpuCores: number;
  gpu: string;
  vram: string;
  gpuDriverVersion?: string;
  isLaptop?: boolean;
  deviceModeLabel?: string;
  chassisTypes?: number[];
  isAmdGpu?: boolean;
  isAmdUlpsEnabled?: boolean | null;
  xmpNeedsAttentionDesktop?: boolean;
  detectedUsbPeripherals?: DetectedUsbPeripheral[];
  ramTotalGb: number | null;
  ramFreeGb?: number | null;
  ramSpeedMhz: number | null;
  ramRatedSpeedMhz?: number | null;
  ramType: string;
  ramChannelCount?: number | null;
  ramChannelMode?: string;
  cpuTempCelsius?: number | null;
  processorMaxThrottlePercent?: number;
  currentDnsPreset?: string;
  isMouseAccelerationDisabled?: boolean | null;
  refreshRateHz?: number | null;
  networkType: 'Ethernet' | 'Wi-Fi' | 'Cellular' | 'Не определено';
  networkAdapterName: string;
  networkWarning?: string;
  osVersion: string;
  powerSchemeName?: string;
  isUltimatePowerActive?: boolean;
  isNetworkThrottled?: boolean | null;
  backgroundProcessCount?: number | null;
  hagsEnabled?: boolean | null;
  gameModeEnabled?: boolean | null;
  gameDvrEnabled?: boolean | null;
  systemDriveFreeGb?: number | null;
  systemDriveTotalGb?: number | null;
  steamDetected?: boolean | null;
  bios: BiosInfo;
}

export interface FrameBenchmarkResult {
  isRunning: boolean;
  fps: number;
  low1PercentFps: number;
  avgFrameTimeMs: number;
  maxFrameTimeMs: number;
  framesSampled: number;
  measuredHz: number;
}

export interface MousePollingResult {
  measuredHz: number;
  peakHz: number;
  avgIntervalMs: number;
  samples: number;
  stabilityPercent: number;
}

export interface NetworkPingProbe {
  id: number;
  serverName: string;
  region: string;
  latencyMs: number;
  lost: boolean;
  timestamp: number;
}

export interface NetworkHealth {
  isTesting: boolean;
  probesCompleted: number;
  totalProbes: number;
  probes: NetworkPingProbe[];
  avgPing: number;
  jitter: number;
  packetLossPercent: number;
  statusRating: 'optimal' | 'moderate' | 'critical' | 'untested';
  selectedServer: string;
  errorMessage?: string;
}

export interface ValveRelayPingItem {
  regionName: string;
  host: string;
  pingMs: number | null;
  status: 'ok' | 'timeout' | 'unreachable';
}

export interface BufferbloatTestResult {
  idlePingMs: number;
  loadedPingMs: number;
  deltaMs: number;
  grade: 'A+' | 'A' | 'B' | 'C' | 'N/A';
  summary: string;
  recommendedMaxPing: number;
  relays: ValveRelayPingItem[];
  testedAt: number;
}

export interface MtrHopItem {
  hop: number;
  host: string;
  lossPercent: number;
  avgMs: number | null;
  maxMs: number | null;
  status: 'ok' | 'warn' | 'loss' | 'timeout';
}

export interface MtrRouteReport {
  regionKey: string;
  regionName: string;
  targetHost: string;
  hops: MtrHopItem[];
  verdict: string;
  suspectScope: 'local' | 'isp' | 'clean' | 'unavailable';
  source: 'traceroute' | 'tcp_fallback';
  testedAt: number;
}

export interface DriverItem {
  id: string;
  category: 'gpu' | 'audio' | 'network' | 'chipset' | 'display';
  name: string;
  currentVersion: string;
  latestVersion: string;
  releaseDate: string;
  isUpToDate: boolean;
  provider: string;
  downloadSizeMb?: number;
}

export interface DriverCenterState {
  status: 'needs_local_scan' | 'scanning' | 'up_to_date' | 'updates_available' | 'updating' | 'completed';
  items: DriverItem[];
  progressPercent: number;
  currentUpdatingDevice?: string;
  lastCheckedDate: string;
}

export interface OptimizationStep {
  id: number;
  title: string;
  subtitle: string;
  technicalDetails: string;
  status: 'pending' | 'running' | 'completed' | 'failed';
  commandPreview: string;
  durationMs: number;
}

export interface OptimizationState {
  status: 'idle' | 'running' | 'completed' | 'reverted';
  currentStepIndex: number;
  steps: OptimizationStep[];
  logs: string[];
  backupPath: string;
  readinessBefore: number;
  readinessAfter: number;
  appliedAt?: string;
}

export interface CSharpSourceFile {
  path: string;
  category: 'project' | 'xaml' | 'service' | 'config';
  language: 'csharp' | 'xml' | 'json';
  description: string;
  code: string;
}

export interface AIBottleneck {
  component: string;
  issue: string;
  impactOnCS2: string;
  severity: 'low' | 'medium' | 'high';
}

export interface AIRecommendation {
  id: string;
  title: string;
  category: string;
  safeDescription: string;
  exactCommandOrAction: string;
  riskLevel: string;
  expectedBenefit: string;
  requiresUserConfirmation: boolean;
  userApproved?: boolean;
}

export interface AIBiosRecommendation {
  stepNumber: number;
  settingName: string;
  currentDetectedState: string;
  recommendedAction: string;
  biosMenuPath: string;
  cs2Impact: string;
  priority: 'critical' | 'recommended' | 'optional';
}

export interface AIAnalysisResult {
  overallVerdict: string;
  readinessScoreAI: number;
  biosSummary: string;
  biosRecommendations: AIBiosRecommendation[];
  bottlenecks: AIBottleneck[];
  actionableRecommendations: AIRecommendation[];
  cs2RecommendedLaunchArgs: string;
  safetyDisclaimer: string;
}

export interface AIChatMessage {
  id: string;
  role: 'user' | 'model';
  text: string;
  timestamp: number;
}
