// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A quick replay without .NET (the server's runner, `auditus-plugin run --replay`, is the reference and decides): loads the bundled `dist/plugin.js` of a plugin folder into a bare
 * `node:vm` context (no globals but `auditus`, a frozen `ctx`, no `fetch`, `console`, timers or `process`), plays a recording
 * with a fake `ctx.call` that serves declared routes only, and compares the outcome with the expectation of the recording.
 * It enforces the limits it can: declared routes, placeholder values, query and body keys, 20 calls, 1 MiB per answer, 5 s
 * script time, 2,000 characters of state, the message shape and id characters. Needs `node --experimental-vm-modules`.
 * Its `htmlToText` is a rough copy of the host's (paragraphs, line breaks, a few entities); keep recorded HTML simple so both agree.
 * @param runRecording - Runs one recording against one plugin folder and returns the list of failures (empty = pass)
 * @param lintManifest - Checks the rules of the manifest that a JSON Schema cannot express (also: the name of a built-in channel)
 * @param isBuiltInChannelName - True when a plugin name equals the name of a built-in channel, ignoring case, spaces and punctuation
 * @param lintI18n - Checks the translation files of a plugin folder against its manifest
 */
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import vm from 'node:vm';
import { lintScript } from './script-lint.mjs';

const MAX_CALLS = 20;
const MAX_ANSWER_CHARS = 1024 * 1024;
const MAX_STATE_CHARS = 2000;
const MAX_MESSAGES = 100;
const MAX_ID_CHARS = 98;
const SCRIPT_TIMEOUT_MS = 5000;
const STATUS_UNAUTHORIZED = 401;
const STATUS_RATE_LIMITED = 429;
const STATUS_REDIRECT_FROM = 300;
const STATUS_CLIENT_ERROR_FROM = 400;
const STATUS_SERVER_ERROR_FROM = 500;
const ID_PATTERN = /^[A-Za-z0-9._~:@!$+=-]+$/u;
const PATH_VALUE_PATTERN = /^[A-Za-z0-9._~:@!$+=-]{1,200}$/u;
const TIMESTAMP_PATTERN = /^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z$/u;
const KINDS = new Set(['mention', 'reply', 'direct']);
const LANGUAGES = ['de', 'en', 'fr', 'it'];
const TEXT_LIMITS = { name: 60, description: 300, label: 80, help: 400 };
const BUILT_IN_CHANNEL_NAMES = new Set([
  'DISCORD', 'DISCOURSE', 'FACEBOOK', 'HACKERNEWS', 'IMAP', 'INSTAGRAM', 'LINKEDIN', 'MAIL', 'MASTODON', 'MISSKEY', 'PINTEREST', 'PLUGIN', 'QUORA',
  'REDDIT', 'SIGNAL', 'SLACK', 'SNAPCHAT', 'TEAMS', 'TELEGRAM', 'TIKTOK', 'TUMBLR', 'WHATSAPP',
]);
const FORMAT_CHARACTER = /(?![\u200c\u200d])\p{Cf}/u;
const MESSAGE_KEYS = ['id', 'conversation', 'kind', 'senderName', 'senderAddress', 'text', 'createdUtc', 'isBot'];

const ENTITIES = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: ' ' };
const SKIPPED_BLOCKS = new Set(['script', 'style']);

const decodeEntities = (text) =>
  text.replace(/&(#x[0-9a-f]{1,6}|#[0-9]{1,7}|[a-z]{2,5});/giu, (whole, name) => {
    if (name.startsWith('#')) {
      const code = name[1] === 'x' || name[1] === 'X' ? Number.parseInt(name.slice(2), 16) : Number.parseInt(name.slice(1), 10);
      return code > 0 && code <= 0x10ffff ? String.fromCodePoint(code) : whole;
    }
    return ENTITIES[name.toLowerCase()] ?? whole;
  });

/**
 * Approximation of `auditus.htmlToText`: a `p` start tag after some text starts a paragraph, `br` a line, script and style are
 * skipped, every other tag is dropped and its text kept, character references are decoded.
 */
export const htmlToText = (html) => {
  const tag = /<(\/?)([A-Za-z][A-Za-z0-9]*)(?:\s[^>]*)?>|<!--[\s\S]*?-->/gu;
  let out = '';
  let skipped = 0;
  let last = 0;
  const addText = (text) => {
    if (skipped === 0) out += decodeEntities(text);
  };
  for (const match of html.matchAll(tag)) {
    addText(html.slice(last, match.index));
    last = match.index + match[0].length;
    const closing = match[1] === '/';
    const name = (match[2] ?? '').toLowerCase();
    if (SKIPPED_BLOCKS.has(name)) skipped = closing ? Math.max(0, skipped - 1) : skipped + 1;
    else if (skipped === 0 && name === 'p' && !closing && out.length > 0) out += '\n\n';
    else if (skipped === 0 && name === 'br' && !closing) out += '\n';
  }
  addText(html.slice(last));
  return out.replace(/\r\n?/gu, '\n').replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f]/gu, '').trim();
};

const stable = (value) => JSON.stringify(value, (_, inner) =>
  inner && typeof inner === 'object' && !Array.isArray(inner)
    ? Object.fromEntries(Object.keys(inner).sort().map((key) => [key, inner[key]]))
    : inner);

const asText = (record) => Object.fromEntries(Object.entries(record ?? {}).map(([key, value]) => [key, String(value)]));

const readJson = (path) => JSON.parse(readFileSync(path, 'utf8'));

const placeholders = (path) => [...path.matchAll(/\{([A-Za-z0-9]+)\}/gu)].map((match) => match[1]);

/**
 * Rules of the manifest that need two places at once.
 * @param manifest - The parsed manifest.json
 */
export const isBuiltInChannelName = (name) => BUILT_IN_CHANNEL_NAMES.has(name.replace(/[^\p{L}\p{N}]/gu, '').toUpperCase());

export const lintManifest = (manifest) => {
  const errors = [];
  if (typeof manifest.name === 'string' && isBuiltInChannelName(manifest.name)) errors.push(`name ${manifest.name} is the name of a built-in channel`);
  const fields = manifest.fields ?? [];
  const keys = fields.map((field) => field.key);
  if (new Set(keys).size !== keys.length) errors.push('field keys are not unique');
  const hosts = fields.filter((field) => field.type === 'host');
  if (hosts.length > 1) errors.push('more than one host field');
  const hostKey = hosts[0]?.key;
  const fieldOfType = (key, type) => fields.some((field) => field.key === key && field.type === type);
  const auth = manifest.auth ?? {};
  for (const [name, rule] of Object.entries(auth)) {
    if (!fieldOfType(rule.secret, 'secret')) errors.push(`auth ${name}: secret ${rule.secret} is not a secret field`);
    if (rule.type === 'basic' && !fieldOfType(rule.user, 'text')) errors.push(`auth ${name}: user ${rule.user} is not a text field`);
  }
  const names = (manifest.routes ?? []).map((route) => route.name);
  if (new Set(names).size !== names.length) errors.push('route names are not unique');
  for (const route of manifest.routes ?? []) {
    const label = `route ${route.name}`;
    const authName = route.auth ?? 'none';
    if (authName !== 'none' && !(authName in auth)) errors.push(`${label}: unknown auth ${authName}`);
    if (authName in auth && auth[authName].type === 'body') {
      if (route.method !== 'POST') errors.push(`${label}: a body credential needs a POST route`);
      if ((route.body ?? []).includes(auth[authName].key)) errors.push(`${label}: the script may not set the credential key ${auth[authName].key}`);
    }
    const hostPlaceholder = route.host.match(/^\{(.+)\}$/u)?.[1];
    if (hostPlaceholder !== undefined && hostPlaceholder !== hostKey) errors.push(`${label}: host ${route.host} is not the host field`);
    const own = placeholders(route.path);
    if (new Set(own).size !== own.length) errors.push(`${label}: path placeholders repeat`);
  }
  const linkHost = manifest.openLink?.match(/^https:\/\/\{([^}]+)\}/u)?.[1];
  if (linkHost !== undefined && linkHost !== hostKey) errors.push(`openLink host {${linkHost}} is not the host field`);
  for (const field of fields) {
    if (field.type === 'host' && field.maxLength !== undefined) errors.push('a host field has no maxLength');
  }
  return errors;
};

/**
 * Checks i18n/*.json of a plugin folder against its manifest: only de, en, fr, it; texts as in the manifest; no unknown field.
 * @param dir - The plugin folder
 * @param manifest - The parsed manifest.json
 */
export const lintI18n = (dir, manifest) => {
  const errors = [];
  const folder = join(dir, 'i18n');
  if (!existsSync(folder)) return errors;
  const keys = new Set((manifest.fields ?? []).map((field) => field.key));
  for (const file of readdirSync(folder)) {
    const language = file.replace(/\.json$/u, '');
    if (!file.endsWith('.json') || !LANGUAGES.includes(language)) {
      errors.push(`i18n/${file}: only de, en, fr and it are allowed`);
      continue;
    }
    const texts = readJson(join(folder, file));
    for (const key of Object.keys(texts)) {
      if (!['name', 'description', 'fields'].includes(key)) errors.push(`i18n/${file}: unknown key ${key}`);
    }
    for (const top of ['name', 'description']) {
      if (texts[top] !== undefined && (typeof texts[top] !== 'string' || texts[top].length > TEXT_LIMITS[top] || /[<>]/u.test(texts[top]) || FORMAT_CHARACTER.test(texts[top]))) {
        errors.push(`i18n/${file}: invalid ${top}`);
      }
    }
    if (typeof texts.name === 'string' && isBuiltInChannelName(texts.name)) errors.push(`i18n/${file}: the name ${texts.name} is the name of a built-in channel`);
    for (const [key, entry] of Object.entries(texts.fields ?? {})) {
      if (!keys.has(key)) errors.push(`i18n/${file}: field ${key} does not exist`);
      for (const [part, text] of Object.entries(entry)) {
        if (!['label', 'help'].includes(part) || typeof text !== 'string' || text.length > TEXT_LIMITS[part] || /[<>]/u.test(text) || FORMAT_CHARACTER.test(text)) {
          errors.push(`i18n/${file}: invalid fields.${key}.${part}`);
        }
      }
    }
  }
  return errors;
};

const checkMessage = (message, nowUtc, label, failures) => {
  if (message === null || typeof message !== 'object' || Array.isArray(message)) {
    failures.push(`${label}: not an object`);
    return;
  }
  for (const key of Object.keys(message)) {
    if (!MESSAGE_KEYS.includes(key)) failures.push(`${label}: unknown field ${key}`);
  }
  if (typeof message.id !== 'string' || !ID_PATTERN.test(message.id)) failures.push(`${label}: invalid id`);
  if (message.conversation !== undefined && (typeof message.conversation !== 'string' || !ID_PATTERN.test(message.conversation))) {
    failures.push(`${label}: invalid conversation`);
  }
  if (`${message.conversation ?? ''}${message.id ?? ''}`.length > MAX_ID_CHARS) failures.push(`${label}: id and conversation exceed ${MAX_ID_CHARS} characters`);
  if (!KINDS.has(message.kind)) failures.push(`${label}: invalid kind`);
  for (const key of ['senderName', 'senderAddress']) {
    if (typeof message[key] !== 'string' || message[key].length === 0) failures.push(`${label}: empty ${key}`);
  }
  if (typeof message.text !== 'string') failures.push(`${label}: text is not a string`);
  if (typeof message.createdUtc !== 'string' || !TIMESTAMP_PATTERN.test(message.createdUtc)) failures.push(`${label}: createdUtc is not YYYY-MM-DDTHH:MM:SSZ`);
  else if (message.createdUtc > nowUtc) failures.push(`${label}: createdUtc is in the future; clamp it to ctx.nowUtc`);
  if (typeof message.isBot !== 'boolean') failures.push(`${label}: isBot is not a boolean`);
};

const checkResult = (entry, result, recording, failures) => {
  if (entry === 'check') {
    const ok = result === null
      || (typeof result === 'object' && typeof result.userId === 'string' && typeof result.userName === 'string' && result.userId.length > 0);
    if (!ok) failures.push('check must return null or { userId, userName }');
    return;
  }
  if (entry === 'readOne') {
    if (result !== null) checkMessage(result, recording.nowUtc, 'readOne', failures);
    return;
  }
  if (result === null || typeof result !== 'object') {
    failures.push('read must return { messages, state, complete }');
    return;
  }
  const limit = Math.min(MAX_MESSAGES, recording.maxMessages ?? MAX_MESSAGES);
  if (!Array.isArray(result.messages)) failures.push('messages is not an array');
  else {
    if (result.messages.length > limit) failures.push(`more than ${limit} messages`);
    result.messages.forEach((message, index) => checkMessage(message, recording.nowUtc, `messages[${index}]`, failures));
  }
  if (result.state !== null && (typeof result.state !== 'string' || result.state.length > MAX_STATE_CHARS)) {
    failures.push(`state must be null or a string of at most ${MAX_STATE_CHARS} characters`);
  }
  if (typeof result.complete !== 'boolean') failures.push('complete is not a boolean');
  for (const key of Object.keys(result)) {
    if (!['messages', 'state', 'complete'].includes(key)) failures.push(`unknown field ${key} in the result of read`);
  }
};

const createHost = (manifest, recording) => {
  const routes = new Map(manifest.routes.map((route) => [route.name, route]));
  const expected = (recording.calls ?? []).map((call) => ({
    ...call,
    key: stable({ route: call.route, path: asText(call.path), query: asText(call.query), body: call.body ?? null }),
    used: false,
  }));
  const host = { ended: null, calls: 0, notes: [], failures: [], expected, next: 0 };

  const end = (code) => {
    host.ended ??= code;
  };

  host.call = (route, argumentsJson) => {
    if (host.ended !== null) return null;
    host.calls += 1;
    if (host.calls > MAX_CALLS) {
      end('pluginFailed');
      return null;
    }
    const definition = routes.get(route);
    const args = argumentsJson === null ? {} : JSON.parse(argumentsJson);
    const problem = (text) => {
      host.failures.push(`call ${host.calls} (${route}): ${text}`);
      end('pluginFailed');
      return null;
    };
    if (definition === undefined) return problem('route is not declared in the manifest');
    const wantedPlaceholders = placeholders(definition.path);
    const path = asText(args.path);
    if (stable(Object.keys(path).sort()) !== stable([...wantedPlaceholders].sort())) return problem(`path must have exactly ${wantedPlaceholders.join(', ') || 'no values'}`);
    for (const [name, value] of Object.entries(path)) {
      if (!PATH_VALUE_PATTERN.test(value) || value === '.' || value === '..') return problem(`path value ${name} is not one safe segment (allowed: [A-Za-z0-9._~:@!$+=-], not . or ..)`);
    }
    const query = asText(args.query);
    for (const key of Object.keys(query)) {
      if (!(definition.query ?? []).includes(key)) return problem(`query key ${key} is not declared`);
    }
    if (args.body !== undefined) {
      if (definition.method !== 'POST') return problem('only a POST route takes a body');
      for (const key of Object.keys(args.body)) {
        if (!(definition.body ?? []).includes(key)) return problem(`body key ${key} is not declared`);
      }
    }
    const key = stable({ route, path, query, body: args.body ?? null });
    const index = recording.callOrder === 'keyed'
      ? host.expected.findIndex((call) => !call.used && call.key === key)
      : (host.expected[host.next] !== undefined && host.expected[host.next].key === key ? host.next : -1);
    if (index < 0) return problem(`not in the recording${recording.callOrder === 'keyed' ? '' : ' at this position'}: ${key}`);
    host.expected[index].used = true;
    host.next += 1;
    const { status, json = null } = host.expected[index].answer;
    if (status === STATUS_UNAUTHORIZED) end('signInRequired');
    else if (status === STATUS_RATE_LIMITED) end('pluginRateLimited');
    else if (status >= STATUS_SERVER_ERROR_FROM || (status >= STATUS_REDIRECT_FROM && status < STATUS_CLIENT_ERROR_FROM)) end('pluginUnavailable');
    if (host.ended !== null) return null;
    const text = JSON.stringify({ status, json });
    if (text.length > MAX_ANSWER_CHARS) {
      end('pluginFailed');
      return null;
    }
    return text;
  };
  return host;
};

const BRIDGE_SOURCE = `(function (bridge) {
  const freeze = (value) => {
    if (value && typeof value === 'object') { Object.values(value).forEach(freeze); Object.freeze(value); }
    return value;
  };
  let stopped = false;
  const make = (data) => freeze({
    settings: data.settings, account: data.account, state: data.state, sinceUtc: data.sinceUtc, nowUtc: data.nowUtc,
    maxMessages: data.maxMessages,
    call: (route, args) => {
      if (stopped) throw new Error('the host ended this run');
      const answer = bridge.call(String(route), args === undefined ? null : JSON.stringify(args));
      if (answer === null) { stopped = true; throw new Error('the host ended this run'); }
      return freeze(JSON.parse(answer));
    },
    note: (code) => { bridge.note(String(code)); },
  });
  return {
    auditus: freeze({ htmlToText: (html) => bridge.htmlToText(String(html)) }),
    make,
    run: (fn, args) => { const value = fn(...args); return value === undefined ? undefined : JSON.stringify(value); },
  };
})`;

/** Keeps every module and its context alive: Node 24 crashes now and then (0xC0000005) when one is collected during the tests. */
const KEPT_MODULES = [];

const loadModule = async (context, source, file, timeoutMs) => {
  const module = new vm.SourceTextModule(source, { context, identifier: pathToFileURL(file).href });
  KEPT_MODULES.push(module, context);
  await module.link((specifier) => {
    throw new Error(`imports are not allowed: ${specifier}`);
  });
  await module.evaluate({ timeout: timeoutMs });
  return module.namespace;
};

/**
 * Plays one recording against the bundled plugin of a folder.
 * @param pluginDir - The plugin folder; `dist/plugin.js` must exist (run `npm run build` first)
 * @param recording - The parsed recording
 * @param options - bundle: another bundle file; timeoutMs: script time limit in milliseconds (default 5000)
 * @returns The list of failures; an empty list means the recording passed
 */
export const runRecording = async (pluginDir, recording, options = {}) => {
  const timeoutMs = options.timeoutMs ?? SCRIPT_TIMEOUT_MS;
  if (vm.SourceTextModule === undefined) throw new Error('start node with --experimental-vm-modules');
  const manifest = readJson(join(pluginDir, 'manifest.json'));
  const bundle = options.bundle ?? join(pluginDir, 'dist', 'plugin.js');
  if (!existsSync(bundle)) throw new Error(`${bundle} is missing; run "npm run build" in the plugin folder first`);
  const failures = options.bundle === undefined ? lintScript(readFileSync(bundle, 'utf8')) : [];
  const secretKeys = new Set((manifest.fields ?? []).filter((field) => field.type === 'secret').map((field) => field.key));
  const openFields = (manifest.fields ?? []).filter((field) => field.type !== 'secret');
  for (const key of Object.keys(recording.settings)) {
    if (secretKeys.has(key)) failures.push(`settings contains the secret field ${key}; a recording never holds a secret`);
    else if (!openFields.some((field) => field.key === key)) failures.push(`settings contains the unknown field ${key}`);
  }
  for (const field of openFields.filter((candidate) => candidate.required)) {
    if (recording.settings[field.key] === undefined) failures.push(`settings lacks the required field ${field.key}`);
  }
  const host = createHost(manifest, recording);
  const context = vm.createContext(Object.create(null), { codeGeneration: { strings: false, wasm: false } });
  vm.runInContext('delete globalThis.console; delete globalThis.WebAssembly;', context);
  const bridge = vm.runInContext(BRIDGE_SOURCE, context, { timeout: timeoutMs })({
    call: host.call,
    note: (code) => host.notes.push(code),
    htmlToText,
  });
  Object.defineProperty(context, 'auditus', { value: bridge.auditus, enumerable: true });
  const namespace = await loadModule(context, readFileSync(bundle, 'utf8'), bundle, timeoutMs);
  for (const name of ['check', 'read', 'readOne']) {
    if (typeof namespace[name] !== 'function') failures.push(`the bundle does not export the function ${name}`);
  }
  const state = recording.stateJson !== undefined ? JSON.stringify(recording.stateJson) : (recording.state ?? null);
  const data = {
    settings: recording.settings,
    account: recording.entry === 'check' ? null : recording.account,
    state: recording.entry === 'check' ? null : state,
    sinceUtc: recording.sinceUtc,
    nowUtc: recording.nowUtc,
    maxMessages: recording.maxMessages ?? MAX_MESSAGES,
  };
  const ctx = bridge.make(vm.runInContext(`(${JSON.stringify(data)})`, context));
  const entryArguments = recording.entry === 'readOne' ? [ctx, recording.id, recording.conversation ?? null] : [ctx];
  let outcome;
  try {
    Object.assign(context, { __run: bridge.run, __fn: namespace[recording.entry], __args: entryArguments });
    const json = vm.runInContext('__run(__fn, __args)', context, { timeout: timeoutMs });
    outcome = { result: json === undefined ? undefined : JSON.parse(json) };
  } catch (error) {
    const timedOut = error?.code === 'ERR_SCRIPT_EXECUTION_TIMEOUT';
    outcome = { error: timedOut ? 'pluginTimeLimit' : 'pluginFailed', detail: String(error?.message ?? error) };
  }
  for (const name of ['__run', '__fn', '__args']) delete context[name];
  if (host.ended !== null) outcome = { error: host.ended };
  failures.push(...host.failures);

  const expectation = recording.expect;
  if (outcome.error !== undefined) {
    if (expectation.error !== outcome.error) {
      failures.push(`the run ended with ${outcome.error}${outcome.detail ? ` (${outcome.detail})` : ''}, expected ${expectation.error ?? 'a result'}`);
    }
  } else if (expectation.error !== undefined) {
    failures.push(`the run returned a result, expected the error ${expectation.error}`);
  } else if (outcome.result === undefined) {
    failures.push('the entry point returned nothing');
  } else {
    checkResult(recording.entry, outcome.result, recording, failures);
    const wanted = expectation.result === null ? null : { ...expectation.result };
    const actual = outcome.result === null ? null : { ...outcome.result };
    if (recording.entry === 'read' && actual !== null && wanted !== null && 'stateJson' in wanted) {
      try {
        actual.state = actual.state === null ? null : JSON.parse(actual.state);
      } catch {
        failures.push('state is not JSON but the recording expects stateJson');
      }
      wanted.state = wanted.stateJson;
      delete wanted.stateJson;
    }
    try {
      assert.deepStrictEqual(actual, wanted);
    } catch (error) {
      failures.push(`the result differs from the recording:\n${error.message}`);
    }
  }
  if (expectation.notes !== undefined) {
    try {
      assert.deepStrictEqual(host.notes, expectation.notes);
    } catch (error) {
      failures.push(`notes differ:\n${error.message}`);
    }
  }
  host.expected.forEach((call, index) => {
    if (!call.used && outcome.error === undefined) failures.push(`expected call ${index + 1} (${call.route}) was never made`);
  });
  return failures;
};
