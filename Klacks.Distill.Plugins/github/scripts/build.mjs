// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Bundles src/plugin.ts into dist/plugin.js (one ES2022 module with the exports check, read and readOne) and copies the files
 * of the package next to it: manifest.json, i18n/, the readable source plugin.ts, README.md and LICENSE. Run it through
 * `npm run build`, which type-checks first. The folder dist/ is what `pack` puts into the ZIP.
 * Template literals are lowered to string concatenation (`supported: { 'template-literal': false }`): the sandbox refuses a plugin.js
 * with a template literal that holds an expression, because it cannot count its memory. Write them in plugin.ts as you like.
 */
import { build } from 'esbuild';
import { cp, mkdir, rm, stat, writeFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const DIST = join(ROOT, 'dist');
const ENTRY = join(ROOT, 'src', 'plugin.ts');
const MAX_SCRIPT_BYTES = 256 * 1024;
const REQUIRED_EXPORTS = ['check', 'read', 'readOne'];
const COPIED_FILES = ['manifest.json', 'README.md', 'LICENSE'];
const FORBIDDEN = [/\beval\s*\(/u, /\bnew\s+Function\b/u, /\bimport\s*\(/u];

const exists = async (path) => stat(path).then(() => true, () => false);

await rm(DIST, { recursive: true, force: true });
await mkdir(DIST, { recursive: true });

const result = await build({
  entryPoints: [ENTRY],
  outfile: join(DIST, 'plugin.js'),
  bundle: true,
  format: 'esm',
  target: 'es2022',
  supported: { 'template-literal': false },
  platform: 'neutral',
  charset: 'utf8',
  minify: false,
  metafile: true,
  logLevel: 'warning',
  write: false,
});

const failures = [];
const inputs = Object.keys(result.metafile.inputs);
if (inputs.length !== 1) failures.push(`the plugin must be the single file src/plugin.ts, but the bundle reads ${inputs.join(', ')}`);
const output = result.outputFiles[0];
const exported = Object.values(result.metafile.outputs)[0]?.exports ?? [];
for (const name of REQUIRED_EXPORTS) {
  if (!exported.includes(name)) failures.push(`src/plugin.ts must export the function ${name}`);
}
if (output.contents.byteLength > MAX_SCRIPT_BYTES) failures.push(`plugin.js is larger than ${MAX_SCRIPT_BYTES} bytes`);
for (const pattern of FORBIDDEN) {
  if (pattern.test(output.text)) failures.push(`plugin.js contains ${pattern}, which the sandbox refuses`);
}
if (failures.length > 0) {
  console.error(failures.join('\n'));
  process.exit(1);
}

await writeFile(output.path, output.contents);
await cp(ENTRY, join(DIST, 'plugin.ts'));
for (const name of COPIED_FILES) {
  if (await exists(join(ROOT, name))) await cp(join(ROOT, name), join(DIST, name));
  else console.warn(`warning: ${name} is missing and will not be in the package`);
}
if (await exists(join(ROOT, 'i18n'))) await cp(join(ROOT, 'i18n'), join(DIST, 'i18n'), { recursive: true });
console.log(`built dist/plugin.js (${output.contents.byteLength} bytes, exports: ${exported.join(', ')})`);
