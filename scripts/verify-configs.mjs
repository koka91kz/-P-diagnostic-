import fs from 'node:fs';
import path from 'node:path';

const rootDir = process.cwd();
let failures = 0;

function fail(msg) {
  console.error(`[FAIL] ${msg}`);
  failures++;
}

function ok(msg) {
  console.log(`[OK] ${msg}`);
}

// 1. Check balanced braces across all C# files (ignoring comments & strings)
function countCSharpBraceDepth(code) {
  let depth = 0;
  let i = 0;
  while (i < code.length) {
    const ch = code[i];
    const next = code[i + 1];

    // Line comment
    if (ch === '/' && next === '/') {
      while (i < code.length && code[i] !== '\n') i++;
      continue;
    }
    // Block comment
    if (ch === '/' && next === '*') {
      i += 2;
      while (i < code.length && !(code[i] === '*' && code[i + 1] === '/')) i++;
      i += 2;
      continue;
    }
    // Verbatim string @"..." or $@"..."
    if ((ch === '@' && next === '"') || (ch === '$' && next === '@' && code[i + 2] === '"') || (ch === '@' && next === '$' && code[i + 2] === '"')) {
      i += ch === '@' && next === '"' ? 2 : 3;
      while (i < code.length) {
        if (code[i] === '"') {
          if (code[i + 1] === '"') {
            i += 2;
            continue;
          }
          i++;
          break;
        }
        i++;
      }
      continue;
    }
    // Regular string "..." or interpolated $"..."
    if (ch === '"' || (ch === '$' && next === '"')) {
      i += ch === '$' ? 2 : 1;
      while (i < code.length) {
        if (code[i] === '\\') {
          i += 2;
          continue;
        }
        if (code[i] === '"') {
          i++;
          break;
        }
        i++;
      }
      continue;
    }
    // Char literal '...'
    if (ch === "'") {
      i++;
      while (i < code.length) {
        if (code[i] === '\\') {
          i += 2;
          continue;
        }
        if (code[i] === "'") {
          i++;
          break;
        }
        i++;
      }
      continue;
    }

    if (ch === '{') depth++;
    else if (ch === '}') depth--;
    if (depth < 0) return depth;
    i++;
  }
  return depth;
}

const csFiles = [];
for (const base of ['', 'Services', 'Windows']) {
  const dir = base ? path.join(rootDir, base) : rootDir;
  if (!fs.existsSync(dir)) continue;
  for (const name of fs.readdirSync(dir)) {
    if (name.endsWith('.cs')) {
      csFiles.push(path.join(dir, name));
    }
  }
}

for (const file of csFiles) {
  const text = fs.readFileSync(file, 'utf8');
  const depth = countCSharpBraceDepth(text);
  if (depth !== 0) {
    fail(`${path.relative(rootDir, file)} has unbalanced brace depth: ${depth}`);
  }
}
ok(`Checked ${csFiles.length} C# files for balanced braces.`);

// 2. Check app.manifest uses asInvoker (never requireAdministrator)
const manifestPath = path.join(rootDir, 'app.manifest');
const manifest = fs.readFileSync(manifestPath, 'utf8');
if (!manifest.includes('level="asInvoker"') || manifest.includes('requireAdministrator')) {
  fail('app.manifest must use level="asInvoker" and must not requireAdministrator.');
} else {
  ok('app.manifest uses safe asInvoker elevation.');
}

// 3. Verify no forced HwSchMode=2 or EnableUlps=0 in active registry setters / TS prompts
const noForcedHagsFiles = [
  'Services/PeripheralsService.cs',
  'Services/SafeCommandService.cs',
  'Services/SystemOptimizationService.cs',
  'Services/HardwareDiagnosticService.cs',
  'server.ts',
];
for (const rel of noForcedHagsFiles) {
  const txt = fs.readFileSync(path.join(rootDir, rel), 'utf8');
  if (/SetValue\(["']HwSchMode["']\s*,\s*2/i.test(txt) || /HwSchMode"\s*\/d\s*2/i.test(txt)) {
    fail(`${rel} contains forced HwSchMode=2 write.`);
  }
  if (/Set-ItemProperty[^\n]*HwSchMode[^\n]*-Value\s*2/i.test(txt)) {
    fail(`${rel} contains PowerShell HwSchMode=2 write.`);
  }
}
ok('Verified no forced HwSchMode=2 registry writes exist.');

// 4. Verify CS2 KeyValues cs2_video.txt builders do not inject invalid // comments
const boostlabData = fs.readFileSync(path.join(rootDir, 'src/data/boostlabData.ts'), 'utf8');
const videoMatch = boostlabData.match(/const content = `("video\.cfg"[\s\S]*?)`;/);
if (!videoMatch) {
  fail('Could not inspect buildCs2VideoTxt in src/data/boostlabData.ts');
} else if (/^\s*\/\//m.test(videoMatch[1])) {
  fail('buildCs2VideoTxt still emits // comment lines inside Valve KeyValues cs2_video.txt.');
} else {
  ok('buildCs2VideoTxt KeyValues output contains no invalid // comments.');
}

// 5. Verify CSHARP_PROJECT_FILES is in sync with disk
const embeddedText = fs.readFileSync(path.join(rootDir, 'src/data/csharpProjectFiles.ts'), 'utf8');
const eqArrayIdx = embeddedText.indexOf('= [');
const entries = JSON.parse(embeddedText.slice(eqArrayIdx + 2, embeddedText.lastIndexOf(']') + 1));
let outOfSync = 0;
for (const entry of entries) {
  const diskPath = path.join(rootDir, entry.path);
  if (fs.existsSync(diskPath)) {
    const diskCode = fs.readFileSync(diskPath, 'utf8').replace(/\r\n/g, '\n');
    if (diskCode !== entry.code) outOfSync++;
  }
}
if (outOfSync > 0) {
  fail(`${outOfSync} embedded file(s) in src/data/csharpProjectFiles.ts are out of sync. Run npm run sync-csharp.`);
} else {
  ok(`All ${entries.length} embedded project files match disk sources.`);
}

// 6. Verify no synthetic Math.sin / Math.cos telemetry loop remains in src/App.tsx
const appTsx = fs.readFileSync(path.join(rootDir, 'src/App.tsx'), 'utf8');
if (/Math\.(?:sin|cos)\s*\(/.test(appTsx)) {
  fail('src/App.tsx contains synthetic Math.sin/Math.cos calls (fake telemetry regression).');
} else {
  ok('src/App.tsx contains zero synthetic Math.sin/Math.cos telemetry loops.');
}

// 6b. Verify MainWindow.xaml.cs and BoostLabProfileService.cs contain zero synthetic Random / EstimateBase* telemetry
const mainCsForHonesty = fs.readFileSync(path.join(rootDir, 'MainWindow.xaml.cs'), 'utf8');
const boostProfileCs = fs.readFileSync(path.join(rootDir, 'Services/BoostLabProfileService.cs'), 'utf8');
if (
  /new Random\s*\(/.test(mainCsForHonesty) ||
  /EstimateBase(?:Fps|Watts)\s*\(/.test(mainCsForHonesty) ||
  /EstimateBase(?:Fps|Watts)\s*\(/.test(boostProfileCs)
) {
  fail('Detected synthetic Random or EstimateBase* telemetry helper.');
} else {
  ok('Zero synthetic Random/EstimateBase* telemetry in MainWindow.xaml.cs and BoostLabProfileService.cs.');
}

// 6c. Guard against CS0246 (missing System.Text for UTF8Encoding) and CS1739 (wrong ApplySelectedNetworkTweaks named args)
if (/\bUTF8Encoding\b/.test(mainCsForHonesty) && !/^\s*using\s+System\.Text\s*;/m.test(mainCsForHonesty)) {
  fail('MainWindow.xaml.cs uses UTF8Encoding without using System.Text;');
} else if (/ApplySelectedNetworkTweaks\([^)]*\b(?:nagle|disableNicPowerSaving|applyDscp46)\s*:/.test(mainCsForHonesty)) {
  fail('MainWindow.xaml.cs calls ApplySelectedNetworkTweaks with invalid named parameter(s).');
} else {
  ok('MainWindow.xaml.cs using System.Text and ApplySelectedNetworkTweaks parameter names verified.');
}

// 6d. Guard against UnauthorizedAccessException on C:\Windows\Temp when running asInvoker
const sysOptCs = fs.readFileSync(path.join(rootDir, 'Services/SystemOptimizationService.cs'), 'utf8');
const safeCmdCs = fs.readFileSync(path.join(rootDir, 'Services/SafeCommandService.cs'), 'utf8');
const quickCleanBody = sysOptCs.match(/public \(int DeletedFiles, double FreedMb\) QuickCleanTempFolder\(\)\s*\{([\s\S]*?)^\s{8}\}/m)?.[1] ?? '';
const safeCleanBody = safeCmdCs.match(/private static string CleanTempFoldersSafely\(\)\s*\{([\s\S]*?)^\s{8}\}/m)?.[1] ?? '';
if (
  !quickCleanBody.includes('try') ||
  !quickCleanBody.includes('Directory.EnumerateFiles') ||
  !safeCleanBody.includes('UnauthorizedAccessException')
) {
  fail('Temp cleanup helpers must safely catch UnauthorizedAccessException when accessing C:\\Windows\\Temp.');
} else {
  ok('Temp cleanup helpers safely handle non-admin UnauthorizedAccessException.');
}

// 6e. Guard honest MMCSS check, laptop Optimus GPU message, and real admin privilege check
const hwDiagCs = fs.readFileSync(path.join(rootDir, 'Services/HardwareDiagnosticService.cs'), 'utf8');
if (
  !hwDiagCs.includes('sysResp <= 10') ||
  !hwDiagCs.includes('specs.IsLaptop') ||
  !hwDiagCs.includes('Optimus') ||
  !sysOptCs.includes('IsRunningAsAdmin()')
) {
  fail('Honest diagnostic/privilege checks failed (MMCSS sysResp <= 10, laptop Optimus guidance, IsRunningAsAdmin).');
} else {
  ok('Verified honest MMCSS check, laptop Optimus guidance, and IsRunningAsAdmin().');
}

// 7. Verify MainWindow.xaml event handlers exist in MainWindow.xaml.cs and key x:Name controls exist in MainWindow.xaml
const mainXaml = fs.readFileSync(path.join(rootDir, 'MainWindow.xaml'), 'utf8');
const mainCs = fs.readFileSync(path.join(rootDir, 'MainWindow.xaml.cs'), 'utf8');
const eventAttrRegex = /\b(?:Click|Checked|Unchecked|TextChanged|MouseLeftButtonDown|KeyDown|SelectionChanged)="([A-Za-z0-9_]+)"/g;
const missingHandlers = new Set();
let m;
while ((m = eventAttrRegex.exec(mainXaml)) !== null) {
  const handler = m[1];
  if (!new RegExp(`\\b${handler}\\s*\\(`).test(mainCs)) {
    missingHandlers.add(handler);
  }
}
if (missingHandlers.size > 0) {
  fail(`MainWindow.xaml references missing handler(s) in MainWindow.xaml.cs: ${[...missingHandlers].join(', ')}`);
} else {
  ok('All MainWindow.xaml event handlers exist in MainWindow.xaml.cs.');
}

const requiredXNames = [
  'BtnBoostAllInOne',
  'BtnRunBufferbloatTest',
  'TxtBufferbloatSummary',
  'CmbMtrRegion',
  'BtnRunMtrRoute',
  'TxtMtrVerdict',
  'TxtMtrHopsSummary',
  'BtnClearChangeLedger',
  'TxtChangeLedgerSummary',
  'ChkPinCs2PCores',
  'SidebarSettingsStatusExpander',
  'TxtSidebarEnabledSummary',
  'TxtSidebarChangedHeader',
  'TxtSidebarChangedSummary',
  'BtnSidebarOpenLedger',
];
const missingXNames = requiredXNames.filter((n) => !mainXaml.includes(`x:Name="${n}"`));
if (missingXNames.length > 0) {
  fail(`Missing required x:Name control(s) in MainWindow.xaml: ${missingXNames.join(', ')}`);
} else {
  ok(`All ${requiredXNames.length} key x:Name controls verified in MainWindow.xaml.`);
}

if (failures > 0) {
  process.exit(1);
}
console.log('ALL CONFIG & CODE INTEGRITY CHECKS PASSED.');
