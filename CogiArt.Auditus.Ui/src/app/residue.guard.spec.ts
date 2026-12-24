// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the product rename: fails when a file outside rename/keep.json still contains an old product word or a retired name,
 * or when rename/keep.json is malformed.
 * All names come from the repo files written by rename.ps1 (rename-stamp.json, legacy-names.json) and the copies placed by the tool
 * (frozen.json, concept-words.json); no product name is written into this spec.
 * Scanned files: directory recursion from the repo root (no git); skipped: rename/**, folders containing .git, symbolic links, build and test output folders, *.log, binary (NUL in the first 8 KB), files over 5 MB, lock files, build folders.
 * Also skipped: CogiArt.Auditus.Api/wwwroot/, generated and git-ignored UI build output (minification hides the allowed concept identifiers); its sources are still scanned.
 * Keep semantics follow the rename tool: paths (glob, / separators, ** any depth) keep whole files; paths + lineRegex keep matching lines;
 * paths + tokenRegex mask matching spans; without paths the regex applies to all files.
 * @param REPO_ROOT - Folder containing .git, found by walking up from this spec
 * @param RENAME_FOLDER - Folder rename/ at the repo root that holds stamp, legacy word list, keep list, frozen strings and concept words
 */
import { closeSync, existsSync, openSync, readdirSync, readFileSync, readSync, statSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';

interface Shapes {
  Stamp: {
    family?: string;
    slots?: Record<string, string>;
    identifiers?: Record<string, string>;
    identifierPrefix?: string;
    hosts?: { old?: string; new?: string }[];
    legacyWords?: string[];
    retired?: string[];
  };
  Legacy: { slots?: Record<string, string[]>; identifiers?: Record<string, string[]>; family?: string[]; hosts?: string[] };
  KeepFile: { keep?: { id?: string; reason?: string; paths?: string[]; lineRegex?: string; tokenRegex?: string }[] };
  ConceptEntry: { word?: string; identifiers?: string[]; identifierPatterns?: string[]; phrases?: string[]; linePatterns?: string[]; verbContexts?: string[] };
  Concept: { identifiers: Set<string>; identifierPatterns: RegExp[]; phrases: string[]; linePatterns: RegExp[]; verbContexts: RegExp[]; dotted: RegExp | null };
  EnumScan: { members: Record<string, RegExp>; current: string | null; depth: number; opened: boolean };
  Rule: { name: string; token: string; pattern: RegExp; word: string | null; checkIdentifier: boolean; codeOnly?: boolean; verb?: boolean; beforeFrozen?: boolean; wordAtEnd?: boolean };
  KeepEntry: { id: string; reason: string; paths: RegExp[]; lineRegex: RegExp | null; tokenRegex: RegExp | null };
  Keep: { entries: Shapes['KeepEntry'][]; problems: string[] };
}

const SCAN_TIMEOUT_MS = 600000;
const RENAME_FOLDER = 'rename';
const STAMP_FILE = 'rename-stamp.json';
const LEGACY_NAMES_FILE = 'legacy-names.json';
const KEEP_FILE = 'keep.json';
const FROZEN_FILE = 'frozen.json';
const CONCEPT_WORDS_FILE = 'concept-words.json';
const BINARY_PROBE_BYTES = 8192;
const MAX_FILE_BYTES = 5 * 1024 * 1024;
const MAX_REPORTED_LINES = 100;
const MAX_LINE_EXCERPT = 140;
const SKIPPED_FOLDERS = ['.git', 'node_modules', 'bin', 'obj', 'dist', 'target', '.angular', 'testresults', 'artifacts', 'coverage', '.vs'];
const IGNORED_PATH_PREFIXES: string[] = ['CogiArt.Auditus.Api/wwwroot/'];
const IGNORED_FILE_SUFFIXES = ['.log'];
const SKIPPED_FILE_NAMES = ['package-lock.json', 'pnpm-lock.yaml', 'cargo.lock'];
const QUOTE_CHARACTERS = ['"', "'", '`'];
const NEGATIVE_EXAMPLES = ["duration", "Operation", "Iteration", "iterations", "Moratorium", "authorised", "authorized", "historis", "Doris", "Orisha", "mail.klacks-software.ch", "klacksy\\/x"];
const SELF_CHECK_WORD = ['Rat', 'io'].join('');
const SELF_CHECK_RETIRED = ['Or', 'is'].join('');
const negativeExamples = (word: string): string[] => {
  const lower = word.toLowerCase();
  return [...NEGATIVE_EXAMPLES, `aspect${lower}\\/`, `x${lower}%2F`, `dura${lower}n\\/x`];
};
const positiveExamples = (word: string, retired: string): string[] => {
  const lower = word.toLowerCase();
  return [word, `${lower}-x`, `${lower}:id`, `${lower}://x`, `'${lower}.'`, `${word}Service`, `${word}foo`, `NAME=${lower}`, `\\n${lower}`, `${lower}svc`, `${lower.toUpperCase()}_X`, retired, `${retired.toLowerCase()}-x`, `${word}.Klacks-Software.CH`, `x\\-${lower}`, `%2F${lower}`, `\\/${lower}\\/x`, `${lower}\\.example`, `${lower}\\-x`, `%2F${lower}%2F`, `${lower}%2E`];
};
const EMPTY_CONCEPT: Shapes['Concept'] = { identifiers: new Set<string>(), identifierPatterns: [], phrases: [], linePatterns: [], verbContexts: [], dotted: null };
const ENUM_FILE_EXTENSIONS = ['cs', 'ts', 'tsx', 'rs'];
const ENUM_IDENTIFIER = /^([A-Za-z_][A-Za-z0-9_]*)\.([A-Za-z_][A-Za-z0-9_]*)$/;
const ENUM_HEADER = /(?<![A-Za-z0-9_])enum\s+(?:class\s+|struct\s+)?([A-Za-z_][A-Za-z0-9_]*)(?![A-Za-z0-9_])/;
const ENUM_COMMENT_START = /^\s*(?:\/\/|\/\*|\*)/;

const findRepoRoot = (): string => {
  let directory = dirname(fileURLToPath(import.meta.url));
  for (;;) {
    if (existsSync(join(directory, '.git'))) return directory;
    const parent = dirname(directory);
    if (parent === directory) throw new Error('No .git folder or file found above ' + dirname(fileURLToPath(import.meta.url)));
    directory = parent;
  }
};

const REPO_ROOT = findRepoRoot();

const escapeRegExp = (value: string): string => value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

const readJson = <T>(name: string): T | null => {
  const path = join(REPO_ROOT, RENAME_FOLDER, name);
  return existsSync(path) ? (JSON.parse(readFileSync(path, 'utf8').replace(/^\uFEFF/, '')) as T) : null;
};

const globToRegExp = (glob: string): RegExp => {
  let source = '^';
  for (let index = 0; index < glob.length; index++) {
    const character = glob[index];
    if (character === '*') {
      if (glob[index + 1] === '*') {
        index++;
        if (glob[index + 1] === '/') {
          index++;
          source += '(?:.*/)?';
        } else {
          source += '.*';
        }
      } else {
        source += '[^/]*';
      }
    } else if (character === '?') {
      source += '[^/]';
    } else {
      source += escapeRegExp(character);
    }
  }
  return new RegExp(source + '$');
};

const appliesTo = (entry: Shapes['KeepEntry'], path: string): boolean => entry.paths.length === 0 || entry.paths.some((regex) => regex.test(path));

const loadKeep = (): Shapes['Keep'] => {
  const entries: Shapes['KeepEntry'][] = [];
  const problems: string[] = [];
  const file = readJson<Shapes['KeepFile']>(KEEP_FILE);
  if (file === null) {
    problems.push('rename/keep.json is missing (copy templates/keep.json.example and review it once per repo)');
    return { entries, problems };
  }
  if (!Array.isArray(file.keep)) {
    problems.push("property 'keep' (array) is missing");
    return { entries, problems };
  }
  const ids = new Set<string>();
  const compile = (pattern: string | undefined, label: string): RegExp | null => {
    if (pattern === undefined) return null;
    try {
      return new RegExp(pattern);
    } catch (error) {
      problems.push(`${label} does not compile: ${(error as Error).message}`);
      return null;
    }
  };
  file.keep.forEach((item, position) => {
    const id = typeof item.id === 'string' ? item.id : '';
    const label = id.trim() === '' ? `entry #${position + 1}` : `entry '${id}'`;
    if (id.trim() === '') problems.push(`${label}: id is missing or empty`);
    else if (ids.has(id)) problems.push(`${label}: duplicate id`);
    else ids.add(id);
    const reason = typeof item.reason === 'string' ? item.reason : '';
    if (reason.trim() === '') problems.push(`${label}: reason is missing or empty`);
    const paths = Array.isArray(item.paths) ? item.paths : [];
    if (paths.length === 0 && item.lineRegex === undefined && item.tokenRegex === undefined) {
      problems.push(`${label}: needs at least one of paths, lineRegex, tokenRegex`);
    }
    entries.push({
      id,
      reason,
      paths: paths.map(globToRegExp),
      lineRegex: compile(item.lineRegex, `${label}: lineRegex`),
      tokenRegex: compile(item.tokenRegex, `${label}: tokenRegex`),
    });
  });
  return { entries, problems };
};

const isWholeFileKept = (keep: Shapes['Keep'], path: string): boolean =>
  keep.entries.some((entry) => entry.paths.length > 0 && entry.lineRegex === null && entry.tokenRegex === null && appliesTo(entry, path));

const lineRegexesFor = (keep: Shapes['Keep'], path: string): RegExp[] =>
  keep.entries.filter((entry) => entry.lineRegex !== null && appliesTo(entry, path)).map((entry) => entry.lineRegex as RegExp);

const tokenRegexesFor = (keep: Shapes['Keep'], path: string): RegExp[] =>
  keep.entries.filter((entry) => entry.tokenRegex !== null && appliesTo(entry, path)).map((entry) => entry.tokenRegex as RegExp);

const BOUNDARY = '(?:(?<![A-Za-z0-9])|(?<=\\\\[nrtbf]))';
const TRAILING_SEPARATOR = '[-_]|\\\\(?=[^A-Za-z0-9])|%2[FfEeDd]';
const ESCAPED_DASH_DOT = ['\\-', '%2D', '%2d', '\\.', '\\\\.', '%2E', '%2e'];
const ESCAPED_DOT = ['\\.', '\\\\.'];
const ESCAPED_SLASH = ['\\/', '%2F', '%2f'];
const VERB_ENDING_EXEMPTION = '(?!(?:ed|er|ers|ing|ings|ation|ations)(?![a-z]))';
const CODE_EXTENSIONS = ['cs', 'ts', 'tsx', 'js', 'mjs', 'cjs', 'yml', 'yaml', 'toml', 'ini', 'env', 'sh', 'ps1', 'psm1', 'bat', 'cmd', 'csproj', 'props', 'targets', 'sql', 'xml', 'conf', 'caddy', 'service', 'dockerfile', 'compose', 'cfg', 'sln', 'slnx'];
const PROSE_NAMES = ['readme', 'license', 'licence', 'changelog', 'notice', 'authors', 'copying'];

const isCodeFile = (relative: string): boolean => {
  const name = relative.substring(relative.lastIndexOf('/') + 1).toLowerCase();
  if (name.startsWith('.env')) return true;
  const dot = name.lastIndexOf('.');
  const extension = dot > 0 ? name.substring(dot + 1) : '';
  if (extension === '') return !PROSE_NAMES.includes(name);
  if (extension === 'json') return !/(^|\/)(i18n|locales?|_locales)\//.test(relative) && !/(^|\/)(de|fr|it|en)\.json$/.test(relative);
  return CODE_EXTENSIONS.includes(extension);
};

const lowerWordPattern = (lower: string): string => {
  const escaped = escapeRegExp(lower);
  const alternatives = [
    `${BOUNDARY}${escaped}(?=${TRAILING_SEPARATOR})`,
    `(?<=[-_/\\\\.@=:]|%2[FfEeDd])${escaped}(?![A-Za-z0-9])`,
    `${BOUNDARY}${escaped}(?=\\.[A-Za-z])`,
    `${BOUNDARY}${escaped}(?=:[A-Za-z]|://)`,
  ];
  for (const quote of QUOTE_CHARACTERS) {
    alternatives.push(`(?<=${quote})${escaped}(?=${quote})`, `(?<=${quote})${escaped}(?=\\.${quote}|[:/@=])`);
  }
  return alternatives.join('|');
};

const gluedPattern = (word: string): string => escapeRegExp(word) + '(?=[a-z])(?!(?:ed|er|ers|ing|ings|ation|ations)(?![a-z]))';

const hostPattern = (host: string): string => '(?<![A-Za-z0-9-])' + escapeRegExp(host) + '(?![A-Za-z0-9-]|\\.[A-Za-z0-9-])';

const buildRules = (stamp: Shapes['Stamp'], legacy: Shapes['Legacy'] | null): Shapes['Rule'][] => {
  const currentWords = new Set<string>(Object.values(stamp.slots ?? {}));
  const slotWords = new Set<string>(stamp.legacyWords ?? []);
  Object.values(legacy?.slots ?? {}).forEach((words) => words.forEach((word) => slotWords.add(word)));
  const families = new Set<string>(legacy?.family ?? []);
  if (stamp.family !== undefined) families.delete(stamp.family);

  const rules: Shapes['Rule'][] = [];
  const bareWords = [...slotWords].filter((word) => !currentWords.has(word)).sort();
  for (const word of bareWords) {
    const lower = word.toLowerCase();
    const upper = word.toUpperCase();
    rules.push({ name: 'pascal', token: word, pattern: new RegExp(escapeRegExp(word) + '(?![a-z])', 'g'), word, checkIdentifier: true });
    rules.push({ name: 'upper', token: upper, pattern: new RegExp('(?<![A-Z])' + escapeRegExp(upper) + '(?![A-Z])', 'g'), word, checkIdentifier: true });
    rules.push({ name: 'glued', token: word, pattern: new RegExp(gluedPattern(word), 'g'), word, checkIdentifier: true });
    rules.push({ name: 'lower-path', token: lower, pattern: new RegExp(lowerWordPattern(lower), 'g'), word, checkIdentifier: true });
    rules.push({ name: 'lower-standalone', token: lower, pattern: new RegExp(`${BOUNDARY}${escapeRegExp(lower)}(?![A-Za-z])`, 'g'), word, checkIdentifier: true, codeOnly: true, verb: true });
    rules.push({ name: 'lower-glued', token: lower, pattern: new RegExp(`${BOUNDARY}${escapeRegExp(lower)}(?=[a-z])${VERB_ENDING_EXEMPTION}`, 'g'), word, checkIdentifier: true, verb: true });
    const lowerCamel = word.charAt(0).toLowerCase() + word.slice(1);
    rules.push({ name: 'lower-camel', token: lowerCamel, pattern: new RegExp('(?<![A-Za-z0-9])' + escapeRegExp(lowerCamel) + '(?=[A-Z])', 'g'), word, checkIdentifier: true });
  }

  const compoundWords = [...new Set([...slotWords, ...currentWords])].sort();
  for (const family of [...families].sort()) {
    const familyCamel = family.charAt(0).toLowerCase() + family.slice(1);
    for (const word of compoundWords) {
      const camelForm = familyCamel + word;
      rules.push({ name: 'compound', token: camelForm, pattern: new RegExp('(?<![A-Za-z0-9])' + escapeRegExp(camelForm) + '(?![a-z])', 'g'), word, checkIdentifier: true, wordAtEnd: true });
      const forms = [
        `${family}.${word}`,
        `${family}${word}`,
        `${family} ${word}`,
        `${family.toLowerCase()}-${word.toLowerCase()}`,
        `${family.toLowerCase()}_${word.toLowerCase()}`,
        `${family.toUpperCase()}_${word.toUpperCase()}`,
        `${family.toLowerCase()}.${word.toLowerCase()}`,
        `@${family.toLowerCase()}/${word.toLowerCase()}`,
        ...ESCAPED_DASH_DOT.map((separator) => `${family.toLowerCase()}${separator}${word.toLowerCase()}`),
        ...ESCAPED_SLASH.map((separator) => `@${family.toLowerCase()}${separator}${word.toLowerCase()}`),
        ...ESCAPED_DOT.map((separator) => `${family}${separator}${word}`),
      ];
      for (const form of forms) {
        const isUpperOnly = /[A-Z]/.test(form) && !/[a-z]/.test(form);
        rules.push({ name: 'compound', token: form, pattern: new RegExp(escapeRegExp(form) + (isUpperOnly ? '(?![A-Z])' : '(?![a-z])'), 'g'), word, checkIdentifier: true, wordAtEnd: true });
      }
    }
  }

  const vendorIds = new Set<string>();
  if (stamp.identifierPrefix) {
    for (const word of new Set([...slotWords, ...currentWords])) vendorIds.add(`${stamp.identifierPrefix}.${word.toLowerCase()}`);
  }
  Object.values(legacy?.identifiers ?? {}).forEach((ids) => ids.forEach((id) => vendorIds.add(id)));
  Object.values(stamp.identifiers ?? {}).forEach((id) => vendorIds.delete(id));
  for (const id of [...vendorIds].sort()) {
    rules.push({ name: 'vendor-id', token: id, pattern: new RegExp('(?<![A-Za-z0-9_.-])' + escapeRegExp(id) + '(?![A-Za-z0-9_-])', 'g'), word: null, checkIdentifier: false });
  }

  const currentHosts = new Set<string>((stamp.hosts ?? []).map((entry) => (entry.new ?? '').toLowerCase()));
  const oldHosts = new Set<string>([...(stamp.hosts ?? []).map((entry) => (entry.old ?? '').toLowerCase()), ...(legacy?.hosts ?? []).map((host) => host.toLowerCase())]);
  for (const host of [...oldHosts].filter((value) => value !== '' && !currentHosts.has(value)).sort()) {
    rules.push({ name: 'host', token: host, pattern: new RegExp(hostPattern(host), 'gi'), word: null, checkIdentifier: false, beforeFrozen: true });
  }

  for (const retired of stamp.retired ?? []) {
    for (const form of new Set([retired, retired.toLowerCase(), retired.toUpperCase()])) {
      const retiredPattern = form === retired ? escapeRegExp(form) + '(?![a-z])' : '(?<![A-Za-z])' + escapeRegExp(form) + '(?![A-Za-z])';
      rules.push({ name: 'retired', token: form, pattern: new RegExp(retiredPattern, 'g'), word: null, checkIdentifier: false });
    }
  }
  return rules;
};

const dottedPatternFor = (identifiers: Set<string>): RegExp | null => {
  const dotted = [...identifiers].filter((identifier) => !/^[A-Za-z0-9_]+$/.test(identifier)).sort((left, right) => right.length - left.length);
  return dotted.length === 0 ? null : new RegExp('(?<![A-Za-z0-9_])(?:' + dotted.map(escapeRegExp).join('|') + ')(?![A-Za-z0-9_])', 'g');
};

const maskDotted = (concept: Shapes['Concept'], text: string): string =>
  concept.dotted === null ? text : text.replace(concept.dotted, (match) => ' '.repeat(match.length));

const conceptFor = (entries: Shapes['ConceptEntry'][], word: string): Shapes['Concept'] => {
  const matching = entries.filter((entry) => (entry.word ?? '').toLowerCase() === word.toLowerCase());
  if (matching.length === 0) return EMPTY_CONCEPT;
  const identifiers = new Set(matching.flatMap((entry) => entry.identifiers ?? []));
  return {
    identifiers,
    dotted: dottedPatternFor(identifiers),
    identifierPatterns: matching.flatMap((entry) => (entry.identifierPatterns ?? []).map((pattern) => new RegExp(pattern))),
    phrases: matching.flatMap((entry) => entry.phrases ?? []),
    linePatterns: matching.flatMap((entry) => (entry.linePatterns ?? []).map((pattern) => new RegExp(pattern))),
    verbContexts: matching.flatMap((entry) => (entry.verbContexts ?? []).map((pattern) => new RegExp(pattern))),
  };
};

const matchesConcept = (concept: Shapes['Concept'], identifier: string): boolean =>
  concept.identifiers.has(identifier) || concept.identifierPatterns.some((regex) => regex.test(identifier));

const isAllowedIdentifier = (concept: Shapes['Concept'], identifier: string): boolean =>
  matchesConcept(concept, identifier) ||
  (identifier.length > 0 && identifier.charAt(0) !== identifier.charAt(0).toUpperCase() && matchesConcept(concept, identifier.charAt(0).toUpperCase() + identifier.slice(1)));

const createEnumScan = (entries: Shapes['ConceptEntry'][], words: string[]): Shapes['EnumScan'] => {
  const wanted = new Set(words.map((word) => word.toLowerCase()));
  const collected: Record<string, string[]> = {};
  for (const entry of entries) {
    if (!wanted.has((entry.word ?? '').toLowerCase())) continue;
    for (const identifier of entry.identifiers ?? []) {
      const match = identifier.match(ENUM_IDENTIFIER);
      if (match === null) continue;
      if (collected[match[1]] === undefined) collected[match[1]] = [];
      collected[match[1]].push(match[2]);
    }
  }
  const members: Record<string, RegExp> = {};
  for (const [type, names] of Object.entries(collected)) {
    members[type] = new RegExp('^\\s*(?:\\[[^\\]]*\\]\\s*)*(?:' + [...new Set(names)].map(escapeRegExp).join('|') + ')\\s*(?:=[^,]*)?,?\\s*(?://.*|/\\*.*)?$');
  }
  return { members, current: null, depth: 0, opened: false };
};

const resetEnumScan = (scan: Shapes['EnumScan']): void => {
  scan.current = null;
  scan.depth = 0;
  scan.opened = false;
};

const appliesToEnumScan = (scan: Shapes['EnumScan'], relative: string): boolean =>
  Object.keys(scan.members).length > 0 && ENUM_FILE_EXTENSIONS.includes((relative.split('.').pop() ?? '').toLowerCase());

const updateEnumDepth = (scan: Shapes['EnumScan'], text: string): void => {
  for (const character of text) {
    if (character === '{') {
      scan.depth++;
      scan.opened = true;
    } else if (character === '}') {
      scan.depth--;
    } else {
      continue;
    }
    if (scan.opened && scan.depth <= 0) {
      scan.current = null;
      return;
    }
  }
};

const isProtectedEnumLine = (scan: Shapes['EnumScan'], line: string): boolean => {
  if (scan.current === null) {
    if (ENUM_COMMENT_START.test(line)) return false;
    const header = line.match(ENUM_HEADER);
    if (header !== null && scan.members[header[1]] !== undefined) {
      resetEnumScan(scan);
      scan.current = header[1];
      updateEnumDepth(scan, line.substring((header.index ?? 0) + header[0].length));
    }
    return false;
  }
  const isMember = scan.opened && scan.depth === 1 && scan.members[scan.current].test(line);
  updateEnumDepth(scan, line);
  return isMember;
};

const collectFiles = (directory: string, result: string[]): void => {
  for (const entry of readdirSync(join(REPO_ROOT, directory), { withFileTypes: true })) {
    const relative = directory === '' ? entry.name : `${directory}/${entry.name}`;
    if (entry.isFile()) {
      result.push(relative);
    } else if (entry.isDirectory() && !SKIPPED_FOLDERS.includes(entry.name.toLowerCase()) && !existsSync(join(REPO_ROOT, relative, '.git'))) {
      collectFiles(relative, result);
    }
  }
};

const listRepoFiles = (): string[] => {
  const result: string[] = [];
  collectFiles('', result);
  return result;
};
const isBinary = (path: string): boolean => {
  const descriptor = openSync(path, 'r');
  try {
    const buffer = Buffer.alloc(BINARY_PROBE_BYTES);
    const read = readSync(descriptor, buffer, 0, buffer.length, 0);
    return buffer.subarray(0, read).includes(0);
  } finally {
    closeSync(descriptor);
  }
};

const listScannedFiles = (): string[] =>
  listRepoFiles().filter((relative) => {
    const segments = relative.split('/');
    const name = segments[segments.length - 1].toLowerCase();
    if (relative.startsWith(RENAME_FOLDER + '/')) return false;
    if (segments.some((segment) => SKIPPED_FOLDERS.includes(segment.toLowerCase()))) return false;
    if (IGNORED_PATH_PREFIXES.some((prefix) => relative.startsWith(prefix)) || IGNORED_FILE_SUFFIXES.some((suffix) => name.endsWith(suffix))) return false;
    if (SKIPPED_FILE_NAMES.includes(name) || name.endsWith('.lock')) return false;
    const full = join(REPO_ROOT, relative);
    if (!existsSync(full) || !statSync(full).isFile()) return false;
    return statSync(full).size <= MAX_FILE_BYTES && !isBinary(full);
  });

// Both masks split a line only once something matches: they run per rule, and the licence notices hold lines of over a million characters.
const maskLiterals = (line: string, literals: string[]): string => {
  let characters: string[] | null = null;
  for (const literal of literals.filter((value) => value.length > 0)) {
    let start = line.indexOf(literal);
    while (start >= 0) {
      characters ??= line.split('');
      for (let index = start; index < start + literal.length; index++) characters[index] = ' ';
      start = line.indexOf(literal, start + literal.length);
    }
  }
  return characters === null ? line : characters.join('');
};

const maskRegexes = (line: string, regexes: RegExp[]): string => {
  let characters: string[] | null = null;
  for (const regex of regexes) {
    for (const match of line.matchAll(new RegExp(regex.source, regex.flags.includes('g') ? regex.flags : regex.flags + 'g'))) {
      if (match[0].length === 0) continue;
      const start = match.index ?? 0;
      characters ??= line.split('');
      for (let index = start; index < start + match[0].length; index++) characters[index] = ' ';
    }
  }
  return characters === null ? line : characters.join('');
};

const isIdentifierCharacter = (character: string): boolean => /[A-Za-z0-9_]/.test(character);

const isVerbUse = (concept: Shapes['Concept'], text: string, index: number, length: number): boolean =>
  concept.verbContexts.some((regex) =>
    [...text.matchAll(new RegExp(regex.source, regex.flags.includes('g') ? regex.flags : regex.flags + 'g'))].some(
      (match) => (match.index ?? 0) <= index && (match.index ?? 0) + match[0].length >= index + length,
    ),
  );

const enclosingIdentifier = (line: string, index: number, length: number): string => {
  let start = index;
  while (start > 0 && isIdentifierCharacter(line[start - 1])) start--;
  if (start > 0 && start < index && line[start - 1] === '\\' && 'nrtbf'.includes(line[start])) start++;
  let end = index + length;
  while (end < line.length && isIdentifierCharacter(line[end])) end++;
  return line.substring(start, end);
};

const describeHit = (path: string, line: number, token: string, text: string): string => {
  const trimmed = text.trim();
  const excerpt = trimmed.length > MAX_LINE_EXCERPT ? trimmed.substring(0, MAX_LINE_EXCERPT) + '...' : trimmed;
  return `${path}:${line}  [${token}]  ${excerpt}`;
};

const withMore = (entries: string[]): string[] =>
  entries.length > MAX_REPORTED_LINES ? [...entries.slice(0, MAX_REPORTED_LINES), `... and ${entries.length - MAX_REPORTED_LINES} more`] : entries;

const frozenStrings = (): string[] => readJson<{ frozen?: string[] }>(FROZEN_FILE)?.frozen ?? [];
const conceptEntries = (): Shapes['ConceptEntry'][] => readJson<{ entries?: Shapes['ConceptEntry'][] }>(CONCEPT_WORDS_FILE)?.entries ?? [];

describe('rename residue guard', () => {
  it('has no file outside keep.json containing an old product word or a retired name', () => {
    const keep = loadKeep();
    expect(keep.problems, 'rename/keep.json is invalid, see the keep.json test').toEqual([]);
    const stamp = readJson<Shapes['Stamp']>(STAMP_FILE);
    expect(
      stamp,
      'rename/rename-stamp.json is missing. Run: pwsh -File scripts/rename/rename.ps1 -Mode stamp -Repo <this repo> -Slot <slots>',
    ).not.toBeNull();

    const rules = buildRules(stamp as Shapes['Stamp'], readJson<Shapes['Legacy']>(LEGACY_NAMES_FILE));
    const frozen = frozenStrings();
    const concept = conceptEntries();
    const enumScan = createEnumScan(concept, rules.flatMap((rule) => (rule.word === null ? [] : [rule.word])));
    const conceptByWord = new Map<string, Shapes['Concept']>();
    const conceptOf = (word: string | null): Shapes['Concept'] => {
      if (word === null) return EMPTY_CONCEPT;
      const known = conceptByWord.get(word);
      if (known !== undefined) return known;
      const created = conceptFor(concept, word);
      conceptByWord.set(word, created);
      return created;
    };
    const offenders: string[] = [];

    for (const relative of listScannedFiles()) {
      if (isWholeFileKept(keep, relative)) continue;
      const codeFile = isCodeFile(relative);
      const enumFile = appliesToEnumScan(enumScan, relative);
      resetEnumScan(enumScan);
      const lineKeeps = lineRegexesFor(keep, relative);
      const tokenKeeps = tokenRegexesFor(keep, relative);
      const lines = readFileSync(join(REPO_ROOT, relative), 'utf8').split('\n');
      lines.forEach((rawLine, index) => {
        const line = rawLine.replace(/\r$/, '');
        if (enumFile && isProtectedEnumLine(enumScan, line)) return;
        if (lineKeeps.some((regex) => regex.test(line))) return;
        const hostScan = maskRegexes(line, tokenKeeps);
        const masked = maskLiterals(hostScan, frozen);
        for (const rule of rules) {
          if (rule.codeOnly === true && !codeFile) continue;
          const allowlist = conceptOf(rule.word);
          if (allowlist.linePatterns.some((regex) => regex.test(line))) continue;
          const scan = maskDotted(allowlist, maskLiterals(rule.beforeFrozen === true ? hostScan : masked, allowlist.phrases));
          for (const match of scan.matchAll(rule.pattern)) {
            const start = match.index ?? 0;
            const wordLength = rule.wordAtEnd === true && rule.word !== null ? rule.word.length : match[0].length;
            const wordStart = rule.wordAtEnd === true ? start + match[0].length - wordLength : start;
            if (rule.checkIdentifier && isAllowedIdentifier(allowlist, enclosingIdentifier(line, wordStart, wordLength))) continue;
            if (rule.verb === true && isVerbUse(allowlist, scan, start, match[0].length)) continue;
            offenders.push(describeHit(relative, index + 1, match[0], line));
          }
        }
      });
    }

    expect(
      withMore([...new Set(offenders)]),
      'Old product words or retired names found outside rename/keep.json. Run the rename tool (apply) or, for a deliberate exception, add a reviewed entry to rename/keep.json (or concept-words.json for a professional word).',
    ).toEqual([]);
  }, SCAN_TIMEOUT_MS);

  it('self-check: foreign words are no hits and the product forms are', () => {
    const lower = SELF_CHECK_WORD.toLowerCase();
    const rules = buildRules({ slots: { x: 'Verum' }, legacyWords: [SELF_CHECK_WORD], retired: [SELF_CHECK_RETIRED], hosts: [{ old: `${lower}.klacks-software.ch`, new: 'verum.example.org' }] }, null);
    const isHit = (text: string): boolean => rules.some((rule) => text.search(rule.pattern) >= 0);
    expect(negativeExamples(SELF_CHECK_WORD).filter(isHit), 'foreign words must not be hits').toEqual([]);
    expect(rules.some((rule) => rule.beforeFrozen === true && `${lower}.klacks-software.ch`.search(rule.pattern) >= 0), 'the old host rule must scan the line before frozen strings are masked').toEqual(true);
    expect(positiveExamples(SELF_CHECK_WORD, SELF_CHECK_RETIRED).filter((text) => !isHit(text)), 'product forms must be hits').toEqual([]);
  });

  it('keeps keep.json valid (unique id, non-empty reason, paths or lineRegex or tokenRegex)', () => {
    expect(loadKeep().problems).toEqual([]);
  });
});
