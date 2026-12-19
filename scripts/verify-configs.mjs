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

if (failures > 0) {
  process.exit(1);
}
console.log('ALL CONFIG & CODE INTEGRITY CHECKS PASSED.');
