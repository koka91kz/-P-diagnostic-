import fs from 'node:fs';
import path from 'node:path';

const rootDir = process.cwd();
const targetFile = path.join(rootDir, 'src', 'data', 'csharpProjectFiles.ts');

const sourceText = fs.readFileSync(targetFile, 'utf8');
const markerIdx = sourceText.indexOf('= [');
const arrayStart = markerIdx !== -1 ? markerIdx + 2 : -1;
const arrayEnd = sourceText.lastIndexOf(']');
if (arrayStart === -1 || arrayEnd === -1) {
  throw new Error('Could not parse CSHARP_PROJECT_FILES array bounds');
}

const existingEntries = JSON.parse(sourceText.slice(arrayStart, arrayEnd + 1));
let updatedCount = 0;

const nextEntries = existingEntries.map((entry) => {
  const diskPath = path.join(rootDir, entry.path);
  if (!fs.existsSync(diskPath)) {
    return entry;
  }
  const diskCode = fs.readFileSync(diskPath, 'utf8').replace(/\r\n/g, '\n');
  if (diskCode !== entry.code) {
    updatedCount++;
    return { ...entry, code: diskCode };
  }
  return entry;
});

if (updatedCount > 0) {
  const output = `import { CSharpSourceFile } from "../types";\n\nexport const CSHARP_PROJECT_FILES: CSharpSourceFile[] = ${JSON.stringify(nextEntries, null, 2)};\n`;
  fs.writeFileSync(targetFile, output, 'utf8');
  console.log(`[sync-csharp] Updated ${updatedCount} file(s) in src/data/csharpProjectFiles.ts`);
} else {
  console.log('[sync-csharp] All 45 embedded files are already in sync.');
}
