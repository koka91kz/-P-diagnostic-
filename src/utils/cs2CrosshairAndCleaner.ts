export interface ParsedCrosshairSettings {
  style: number;
  size: number;
  gap: number;
  thickness: number;
  dot: boolean;
  drawOutline: boolean;
  outlineThickness: number;
  colorIndex: number;
  colorR: number;
  colorG: number;
  colorB: number;
  alpha: number;
  tStyle: boolean;
}

const LEGACY_CSGO_COMMANDS = new Set<string>([
  'cl_interp',
  'cl_interp_ratio',
  'cl_updaterate',
  'cl_cmdrate',
  'cl_interpolate',
  'cl_lagcompensation',
  'cl_resend',
  'r_dynamic',
  'r_eyegloss',
  'r_eyemove',
  'muzzleflash_light',
  'mat_queue_mode',
  'mat_disable_bloom',
  'fps_max_menu',
  'cl_bob_lower_amt',
  'cl_bobamt_lat',
  'cl_bobamt_vert',
  'cl_bobcycle',
  'cl_righthand',
  'cl_forcepreload',
  'snd_legacy_surround',
  'dsp_enhance_stereo',
  'net_graph',
  'net_graphpos',
  'net_graphheight',
]);

const LEGACY_LAUNCH_FLAGS = new Set<string>([
  '-high',
  '-threads',
  '-nod3d9ex',
  '-d3d9ex',
  '+mat_queue_mode',
]);

export function parseCrosshairFromAutoexec(cfgText: string): ParsedCrosshairSettings {
  const settings: ParsedCrosshairSettings = {
    style: 4,
    size: 2,
    gap: -3,
    thickness: 0.5,
    dot: false,
    drawOutline: false,
    outlineThickness: 1,
    colorIndex: 1,
    colorR: 50,
    colorG: 250,
    colorB: 50,
    alpha: 255,
    tStyle: false,
  };

  if (!cfgText) return settings;

  const lines = cfgText.split(/\r?\n/);
  for (const raw of lines) {
    const clean = raw.split('//')[0].trim();
    if (!clean) continue;
    const match = clean.match(/^"?([a-zA-Z0-9_]+)"?\s+"?([-+]?\d*\.?\d+)"?/);
    if (!match) continue;
    const key = match[1].toLowerCase();
    const val = Number(match[2]);
    if (!Number.isFinite(val)) continue;

    switch (key) {
      case 'cl_crosshairstyle':
        settings.style = val;
        break;
      case 'cl_crosshairsize':
        settings.size = Math.max(0, Math.min(10, val));
        break;
      case 'cl_crosshairgap':
        settings.gap = Math.max(-10, Math.min(10, val));
        break;
      case 'cl_crosshairthickness':
        settings.thickness = Math.max(0, Math.min(5, val));
        break;
      case 'cl_crosshairdot':
        settings.dot = val >= 1;
        break;
      case 'cl_crosshair_drawoutline':
        settings.drawOutline = val >= 1;
        break;
      case 'cl_crosshair_outlinethickness':
        settings.outlineThickness = Math.max(0.5, Math.min(3, val));
        break;
      case 'cl_crosshaircolor':
        settings.colorIndex = Math.round(val);
        break;
      case 'cl_crosshaircolor_r':
        settings.colorR = Math.max(0, Math.min(255, val));
        break;
      case 'cl_crosshaircolor_g':
        settings.colorG = Math.max(0, Math.min(255, val));
        break;
      case 'cl_crosshaircolor_b':
        settings.colorB = Math.max(0, Math.min(255, val));
        break;
      case 'cl_crosshairalpha':
        settings.alpha = Math.max(40, Math.min(255, val));
        break;
      case 'cl_crosshair_t':
        settings.tStyle = val >= 1;
        break;
    }
  }

  return settings;
}

export function resolveCrosshairCssColor(s: ParsedCrosshairSettings): string {
  const a = Number((s.alpha / 255).toFixed(2));
  switch (s.colorIndex) {
    case 0:
      return `rgba(255, 60, 60, ${a})`;
    case 1:
      return `rgba(60, 255, 90, ${a})`;
    case 2:
      return `rgba(255, 235, 50, ${a})`;
    case 3:
      return `rgba(80, 140, 255, ${a})`;
    case 4:
      return `rgba(0, 255, 255, ${a})`;
    case 5:
      return `rgba(${s.colorR}, ${s.colorG}, ${s.colorB}, ${a})`;
    default:
      return `rgba(60, 255, 90, ${a})`;
  }
}

export function cleanLegacyCsgoAutoexec(rawText: string): {
  cleanedText: string;
  removedCommands: string[];
} {
  const removedCommands: string[] = [];
  if (!rawText.trim()) {
    return { cleanedText: rawText, removedCommands };
  }

  const out: string[] = [];
  const lines = rawText.split(/\r?\n/);

  for (const rawLine of lines) {
    const trimmed = rawLine.trim();
    if (!trimmed || trimmed.startsWith('//')) {
      out.push(rawLine);
      continue;
    }

    const tokens = trimmed.split(/\s+/);
    const first = (tokens[0] || '').replace(/^"|"$/g, '').toLowerCase();

    if (LEGACY_CSGO_COMMANDS.has(first) || LEGACY_LAUNCH_FLAGS.has(first)) {
      removedCommands.push(first);
      continue;
    }

    if (first === 'rate' && tokens[1]) {
      const rVal = Number(tokens[1].replace(/[";]/g, ''));
      if (Number.isFinite(rVal) && (rVal < 196608 || rVal > 1000000)) {
        out.push('rate "786432"');
        removedCommands.push(`rate ${rVal} → 786432`);
        continue;
      }
    }

    out.push(rawLine);
  }

  return {
    cleanedText: out.join('\n'),
    removedCommands,
  };
}
