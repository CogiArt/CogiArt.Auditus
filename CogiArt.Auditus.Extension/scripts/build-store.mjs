// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the store packages of the vault extension (npm run build:store): compiles src/ with tsc into a staging folder, adds static/,
 * and writes per store target an unpacked folder and a deterministic ZIP named with the manifest version, plus the source-code ZIP
 * that addons.mozilla.org asks for because the shipped JavaScript is compiled from TypeScript. Text files are written with LF line
 * endings so a Windows checkout and a Linux one give the same files. Only tracked files go into the source ZIP. The dev build in
 * dist/ (one shared manifest) is not touched.
 * Child processes (tsc, git) are started with a fixed argument list and no shell. Only files git tracks are read (in a rebuild from
 * the source ZIP: the files named in SOURCE-FILES.txt, relative paths only); a symbolic link or an untracked file in static/ stops
 * the build.
 * @param --out - Optional output folder (default: store/ in the extension folder). It is emptied first, so it must not be the
 *   extension folder or one of its parents, and an existing non-empty folder is accepted only when an earlier store build marked it
 */
import { execFileSync } from 'node:child_process';
import { existsSync, lstatSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, extname, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { STORE_TARGETS, targetManifest } from './store-targets.mjs';
import { writeZip } from './zip-writer.mjs';

const PROJECT_ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const REPOSITORY_ROOT = join(PROJECT_ROOT, '..');
const DEFAULT_OUTPUT = join(PROJECT_ROOT, 'store');
const OUT_OPTION = '--out';
const STATIC_FOLDER_NAME = 'static';
const STATIC_FOLDER = join(PROJECT_ROOT, STATIC_FOLDER_NAME);
const OUTPUT_MARKER = '.auditus-store-build';
const SYMLINK_MODE = '120000';
const MANIFEST_FILE = 'manifest.json';
const PACKAGE_FILE = join(PROJECT_ROOT, 'package.json');
const LICENSE_FILE = 'LICENSE';
const SOURCE_LIST_FILE = 'SOURCE-FILES.txt';
const COMPILER_MODULE = 'typescript/bin/tsc';
const BUILD_PROJECT = 'tsconfig.build.json';
const PACKAGE_PREFIX = 'auditus-channel-vault';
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

function assertSafeOutput(folder) {
  const towardsProject = relative(folder, resolve(PROJECT_ROOT));
  if (towardsProject === '' || (!towardsProject.startsWith('..') && !isAbsolute(towardsProject))) {
    throw new Error(`Refusing to empty ${folder}: it is the extension folder or one of its parents.`);
  }
  if (!existsSync(folder)) return;
  if (lstatSync(folder).isSymbolicLink()) throw new Error(`Refusing to empty ${folder}: it is a symbolic link.`);
  if (readdirSync(folder).length > 0 && !existsSync(join(folder, OUTPUT_MARKER))) {
    throw new Error(`Refusing to empty ${folder}: it is not empty and was not written by a store build (no ${OUTPUT_MARKER}).`);
  }
}

function assertRelativePath(path) {
  const badSegment = path.split('/').some((part) => part === '' || part === '.' || part === '..');
  if (badSegment || path.includes('\\') || isAbsolute(path) || /^[A-Za-z]:/.test(path)) {
    throw new Error(`${SOURCE_LIST_FILE} names an unsafe path: ${path}`);
  }
}

function assertRegularFile(path) {
  if (lstatSync(join(PROJECT_ROOT, path)).isSymbolicLink()) throw new Error(`Refusing the symbolic link ${path}.`);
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

const STATIC_PREFIX = `${STATIC_FOLDER_NAME}/`;

function trackedStaticFiles(tracked) {
  const allowed = new Set(tracked.filter((path) => path.startsWith(STATIC_PREFIX)));
  const onDisk = readdirSync(STATIC_FOLDER, { recursive: true, withFileTypes: true })
    .filter((entry) => !entry.isDirectory())
    .map((entry) => `${STATIC_PREFIX}${relative(STATIC_FOLDER, join(entry.parentPath, entry.name)).split(sep).join('/')}`);
  const untracked = onDisk.filter((path) => !allowed.has(path));
  if (untracked.length > 0) throw new Error(`Untracked files in static/ (commit or remove them): ${untracked.join(', ')}`);
  return [...allowed].sort();
}

function copyStatic(folder, staticPaths) {
  for (const path of staticPaths) {
    assertRegularFile(path);
    const target = join(folder, path.slice(STATIC_PREFIX.length));
    mkdirSync(dirname(target), { recursive: true });
    writeFileSync(target, readFileSync(join(PROJECT_ROOT, path)));
  }
}

function compileInto(folder, staticPaths) {
  const compiler = createRequire(import.meta.url).resolve(COMPILER_MODULE);
  execFileSync(process.execPath, [compiler, '-p', BUILD_PROJECT, '--outDir', folder, '--newLine', 'lf', '--sourceMap', 'false'], {
    cwd: PROJECT_ROOT,
    stdio: 'inherit',
  });
  copyStatic(folder, staticPaths);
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

function listedFiles(listFile) {
  const paths = readFileSync(listFile, 'utf8').replace(/\r\n/g, '\n').split('\n').filter((path) => path.length > 0);
  for (const path of paths) {
    assertRelativePath(path);
    if (!existsSync(join(PROJECT_ROOT, path))) throw new Error(`${SOURCE_LIST_FILE} names a missing file: ${path}`);
  }
  return paths;
}

function gitTrackedFiles() {
  const listed = execFileSync('git', ['ls-files', '--cached', '--stage', '-z'], { cwd: PROJECT_ROOT, encoding: 'utf8' });
  const paths = [];
  for (const line of listed.split('\0').filter((entry) => entry.length > 0)) {
    const [info = '', path = ''] = line.split('\t');
    if (info.startsWith(SYMLINK_MODE)) throw new Error(`Refusing the tracked symbolic link ${path}.`);
    if (existsSync(join(PROJECT_ROOT, path))) paths.push(path);
  }
  return paths;
}

function trackedFiles() {
  const listFile = join(PROJECT_ROOT, SOURCE_LIST_FILE);
  const paths = existsSync(listFile) ? listedFiles(listFile) : gitTrackedFiles();
  for (const path of paths) assertRegularFile(path);
  return [...new Set(paths)].sort();
}

function sourceFiles(tracked) {
  return tracked.filter((path) => !SOURCE_EXCLUDED_PREFIXES.some((prefix) => path.startsWith(prefix)));
}

function sourceReadme(version, firefoxZipName) {
  const npmAgent = process.env['npm_config_user_agent'] ?? '';
  const npmVersion = /npm\/(\S+)/.exec(npmAgent)?.[1] ?? 'the npm that ships with the Node.js version above';
  return [
    `# Auditus Channel Vault ${version}: source code for addons.mozilla.org`,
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

function writeSourceZip(output, version, firefoxZipName, tracked) {
  const files = sourceFiles(tracked);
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

const tracked = trackedFiles();
const staticPaths = trackedStaticFiles(tracked);
assertSafeOutput(output);
rmSync(output, { recursive: true, force: true });
mkdirSync(output, { recursive: true });
writeFileSync(join(output, OUTPUT_MARKER), '');
const staging = join(output, '.staging');
compileInto(staging, staticPaths);

const written = [];
for (const target of STORE_TARGETS) {
  const entries = writeTarget(staging, join(output, target), manifest, target);
  const name = `${PACKAGE_PREFIX}-${version}-${target}.zip`;
  writeFileSync(join(output, name), writeZip(entries));
  written.push(name);
}
rmSync(staging, { recursive: true, force: true });
written.push(writeSourceZip(output, version, `${PACKAGE_PREFIX}-${version}-firefox.zip`, tracked));

for (const name of written) console.info(`store package: ${join(output, name)}`);
