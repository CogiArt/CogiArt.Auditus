// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the store packages of the vault extension (npm run build:store): compiles src/ with tsc into a staging folder, adds static/,
 * and writes per store target an unpacked folder and a deterministic ZIP named with the manifest version, plus the source-code ZIP
 * that addons.mozilla.org asks for because the shipped JavaScript is compiled from TypeScript. Text files are written with LF line
 * endings so a Windows checkout and a Linux one give the same files. Only tracked files go into the source ZIP. The dev build in
 * dist/ (one shared manifest) is not touched.
 * Child processes (tsc, git) are started with a fixed argument list and no shell.
 * @param --out - Optional output folder (default: store/ in the extension folder); it is emptied first
 */
import { execFileSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, extname, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { STORE_TARGETS, targetManifest } from './store-targets.mjs';
import { writeZip } from './zip-writer.mjs';

const PROJECT_ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const REPOSITORY_ROOT = join(PROJECT_ROOT, '..');
const DEFAULT_OUTPUT = join(PROJECT_ROOT, 'store');
const OUT_OPTION = '--out';
const STATIC_FOLDER = join(PROJECT_ROOT, 'static');
const MANIFEST_FILE = 'manifest.json';
const PACKAGE_FILE = join(PROJECT_ROOT, 'package.json');
const LICENSE_FILE = 'LICENSE';
const SOURCE_LIST_FILE = 'SOURCE-FILES.txt';
const COMPILER_MODULE = 'typescript/bin/tsc';
const BUILD_PROJECT = 'tsconfig.build.json';
const PACKAGE_PREFIX = 'distill-channel-vault';
const FIREFOX_SOURCE_SUFFIX = 'firefox-source';
const SOURCE_README = 'AMO-SOURCE-README.md';
const SOURCE_EXCLUDED_PREFIXES = ['signing/'];
const TEXT_EXTENSIONS = new Set(['.js', '.mjs', '.ts', '.json', '.html', '.css', '.md', '.txt', '.svg', '.yml', '.gitignore']);
const BINARY_EXTENSIONS = new Set(['.png']);

function outputFolder() {
  const index = process.argv.indexOf(OUT_OPTION);
  const value = index === -1 ? undefined : process.argv[index + 1];
  if (index !== -1 && value === undefined) throw new Error(`${OUT_OPTION} needs a folder.`);
  return value === undefined ? DEFAULT_OUTPUT : resolve(value);
}

function isText(path) {
  const name = path.split('/').pop() ?? path;
  const extension = extname(name) || name;
  if (BINARY_EXTENSIONS.has(extension)) return false;
  if (TEXT_EXTENSIONS.has(extension) || name === LICENSE_FILE) return true;
  throw new Error(`No rule whether ${path} is text or binary: add its extension to build-store.mjs.`);
}

function normalised(path, bytes) {
  return isText(path) ? Buffer.from(bytes.toString('utf8').replace(/\r\n/g, '\n'), 'utf8') : bytes;
}

function listTree(folder) {
  return readdirSync(folder, { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile())
    .map((entry) => relative(folder, join(entry.parentPath, entry.name)).split(sep).join('/'))
    .sort();
}

function byName(left, right) {
  return left.name < right.name ? -1 : left.name > right.name ? 1 : 0;
}

function compileInto(folder) {
  const compiler = createRequire(import.meta.url).resolve(COMPILER_MODULE);
  execFileSync(process.execPath, [compiler, '-p', BUILD_PROJECT, '--outDir', folder, '--newLine', 'lf', '--sourceMap', 'false'], {
    cwd: PROJECT_ROOT,
    stdio: 'inherit',
  });
  cpSync(STATIC_FOLDER, folder, { recursive: true });
}

function writeTarget(stagingFolder, targetFolder, manifest, target) {
  const entries = [];
  for (const path of listTree(stagingFolder)) {
    const bytes =
      path === MANIFEST_FILE
        ? Buffer.from(`${JSON.stringify(targetManifest(manifest, target), null, 2)}\n`, 'utf8')
        : normalised(path, readFileSync(join(stagingFolder, path)));
    mkdirSync(dirname(join(targetFolder, path)), { recursive: true });
    writeFileSync(join(targetFolder, path), bytes);
    entries.push({ name: path, bytes });
  }
  return entries;
}

function sourceFiles() {
  const listFile = join(PROJECT_ROOT, SOURCE_LIST_FILE);
  if (existsSync(listFile)) return readFileSync(listFile, 'utf8').split('\n').filter((path) => path.length > 0);
  const listed = execFileSync('git', ['ls-files', '--cached', '-z'], {
    cwd: PROJECT_ROOT,
    encoding: 'utf8',
  });
  return listed
    .split('\0')
    .filter((path) => path.length > 0 && existsSync(join(PROJECT_ROOT, path)))
    .filter((path) => !SOURCE_EXCLUDED_PREFIXES.some((prefix) => path.startsWith(prefix)))
    .sort();
}

function sourceReadme(version, firefoxZipName) {
  const npmAgent = process.env['npm_config_user_agent'] ?? '';
  const npmVersion = /npm\/(\S+)/.exec(npmAgent)?.[1] ?? 'the npm that ships with the Node.js version above';
  return [
    `# Distill Channel Vault ${version}: source code for addons.mozilla.org`,
    '',
    'The shipped JavaScript is compiled from the TypeScript in `src/` with the TypeScript compiler alone (no bundler, no minifier,',
    'no source maps). The extension has no runtime dependencies; the dev dependencies are pinned in `package-lock.json`.',
    '',
    '## Build environment used for this upload',
    '',
    `- Node.js ${process.version}`,
    `- npm ${npmVersion}`,
    `- Operating system of this build: ${process.platform} ${process.arch}. Any operating system works: the build writes LF line`,
    '  endings and sorted entries, so the files in the package are the same on Windows, macOS and Linux.',
    '- The package accepts Node.js `^22.22.3 || ^24.14.0` (`engines` in `package.json`); no other tool is needed.',
    '',
    '## Steps to rebuild the submitted package',
    '',
    'Run in the folder that holds this README:',
    '',
    '```',
    'npm ci',
    'npm run build:store',
    '```',
    '',
    `The submitted files are then in \`store/firefox/\`, packed as \`store/${firefoxZipName}\`.`,
    '',
  ].join('\n');
}

function writeSourceZip(output, version, firefoxZipName) {
  const files = sourceFiles();
  const entries = files.map((path) => ({ name: path, bytes: normalised(path, readFileSync(join(PROJECT_ROOT, path))) }));
  const licensePath = existsSync(join(PROJECT_ROOT, LICENSE_FILE)) ? join(PROJECT_ROOT, LICENSE_FILE) : join(REPOSITORY_ROOT, LICENSE_FILE);
  if (!files.includes(LICENSE_FILE)) entries.push({ name: LICENSE_FILE, bytes: normalised(LICENSE_FILE, readFileSync(licensePath)) });
  if (!files.includes(SOURCE_LIST_FILE)) {
    entries.push({ name: SOURCE_LIST_FILE, bytes: Buffer.from(`${[...new Set([...files, LICENSE_FILE])].sort().join('\n')}\n`, 'utf8') });
  }
  entries.push({ name: SOURCE_README, bytes: Buffer.from(sourceReadme(version, firefoxZipName), 'utf8') });
  entries.sort(byName);
  const name = `${PACKAGE_PREFIX}-${version}-${FIREFOX_SOURCE_SUFFIX}.zip`;
  writeFileSync(join(output, name), writeZip(entries));
  return name;
}

const output = outputFolder();
const version = JSON.parse(readFileSync(PACKAGE_FILE, 'utf8')).version;
const manifest = JSON.parse(readFileSync(join(STATIC_FOLDER, MANIFEST_FILE), 'utf8'));
if (manifest.version !== version) throw new Error(`static/manifest.json has ${manifest.version}, package.json ${version}.`);

rmSync(output, { recursive: true, force: true });
const staging = join(output, '.staging');
compileInto(staging);

const written = [];
for (const target of STORE_TARGETS) {
  const entries = writeTarget(staging, join(output, target), manifest, target);
  const name = `${PACKAGE_PREFIX}-${version}-${target}.zip`;
  writeFileSync(join(output, name), writeZip(entries));
  written.push(name);
}
rmSync(staging, { recursive: true, force: true });
written.push(writeSourceZip(output, version, `${PACKAGE_PREFIX}-${version}-firefox.zip`));

for (const name of written) console.info(`store package: ${join(output, name)}`);
