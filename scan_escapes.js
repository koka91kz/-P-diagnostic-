const fs = require('fs');
const path = require('path');

function walk(dir) {
  let results = [];
  const list = fs.readdirSync(dir);
  for (const item of list) {
    if (['node_modules', 'dist', 'src', '.git', '.aistudio'].includes(item)) continue;
    const full = path.join(dir, item);
    const stat = fs.statSync(full);
    if (stat.isDirectory()) {
      results = results.concat(walk(full));
    } else if (full.endsWith('.cs')) {
      results.push(full);
    }
  }
  return results;
}

const validEscapes = new Set(["'", '"', '\\', '0', 'a', 'b', 'f', 'n', 'r', 't', 'v', 'u', 'x', 'U']);
const csFiles = walk('.');

let found = 0;
for (const file of csFiles) {
  const code = fs.readFileSync(file, 'utf8');
  const lines = code.split('\n');
  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];
    let inVerbatim = false;
    let inRegular = false;
    for (let c = 0; c < line.length; c++) {
      if (!inVerbatim && !inRegular) {
        if (line[c] === '@' && line[c + 1] === '"') {
          inVerbatim = true;
          c++;
        } else if (line[c] === '"') {
          inRegular = true;
        }
      } else if (inVerbatim) {
        if (line[c] === '"' && line[c + 1] === '"') {
          c++;
        } else if (line[c] === '"') {
          inVerbatim = false;
        }
      } else if (inRegular) {
        if (line[c] === '\\') {
          const next = line[c + 1];
          if (!validEscapes.has(next)) {
            console.log(`[INVALID ESCAPE] ${file}:${i + 1} -> \\${next} in: ${line.trim()}`);
            found++;
          }
          c++;
        } else if (line[c] === '"') {
          inRegular = false;
        }
      }
    }
  }
}
console.log('Total invalid escapes found:', found);
