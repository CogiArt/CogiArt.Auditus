// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tests of the kit: the schemas accept the template and both reference plugins and refuse broken manifests and recordings, the
 * copies of the shared files are identical, every recording of every project passes against the bundled plugin, and the replay
 * itself is as strict as the host (declared routes only, limits, frozen ctx, no globals, host-ended statuses).
 * Build the plugins first with `npm run build-all`.
 */
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { basename, join } from 'node:path';
import test from 'node:test';
import { validate } from './mini-schema.mjs';
import { KIT, PLUGINS, PROJECTS } from './projects.mjs';
import { lintI18n, lintManifest, runRecording } from './replay.mjs';
import { lintScript } from './script-lint.mjs';

const readJson = (path) => JSON.parse(readFileSync(path, 'utf8'));
const manifestSchema = readJson(join(KIT, 'manifest.schema.json'));
const recordingSchema = readJson(join(KIT, 'recording.schema.json'));
const FIXTURE = join(KIT, 'test', 'fixtures', 'misbehaving');
const SHARED_FILES = [['auditus-plugin.d.ts', join('types', 'auditus-plugin.d.ts')], ['template/tsconfig.json', 'tsconfig.json'], ['template/scripts/build.mjs', join('scripts', 'build.mjs')], ['template/.gitignore', '.gitignore']];
const REQUIRED_RECORDINGS = ['first-run', 'follow-up-run', 'empty-result', 'malformed-items', 'not-found'];
const LANGUAGES = ['de', 'en', 'fr', 'it'];
const clone = (value) => JSON.parse(JSON.stringify(value));
const recordingsOf = (project) => {
  const folder = join(project, 'recordings');
  return existsSync(folder) ? readdirSync(folder).filter((file) => file.endsWith('.json')).sort() : [];
};

for (const project of PROJECTS) {
  const name = basename(project);
  const manifest = readJson(join(project, 'manifest.json'));

  test(`${name}: the manifest follows the schema and the cross rules`, () => {
    assert.deepEqual(validate(manifestSchema, manifest), []);
    assert.deepEqual(lintManifest(manifest), []);
  });

  test(`${name}: the bundle holds no template literal with an expression`, () => {
    assert.deepEqual(lintScript(readFileSync(join(project, 'dist', 'plugin.js'), 'utf8')), []);
  });

  test(`${name}: translations exist for de, en, fr and it and fit the manifest`, () => {
    assert.deepEqual(lintI18n(project, manifest), []);
    for (const language of LANGUAGES) assert.ok(existsSync(join(project, 'i18n', `${language}.json`)), `i18n/${language}.json`);
  });

  test(`${name}: the project files are complete and the dev dependencies are pinned`, () => {
    for (const file of ['README.md', 'LICENSE', 'package-lock.json', 'src/plugin.ts', '.gitignore']) assert.ok(existsSync(join(project, file)), file);
    const pack = readJson(join(project, 'package.json'));
    assert.equal(pack.dependencies, undefined, 'a plugin has no runtime dependencies');
    for (const [dependency, version] of Object.entries(pack.devDependencies)) assert.match(version, /^[0-9]+\.[0-9]+\.[0-9]+$/u, `${dependency} must be pinned exactly`);
    assert.match(readFileSync(join(project, 'src', 'plugin.ts'), 'utf8'), /^\/\/ Copyright \(c\) Heribert Gasparoli\. SPDX-License-Identifier: AGPL-3\.0-only\r?\n/u);
  });

  test(`${name}: shared files are identical to the kit's copy`, () => {
    for (const [source, target] of SHARED_FILES) {
      assert.equal(readFileSync(join(project, target), 'utf8'), readFileSync(join(KIT, source), 'utf8'), `${target} differs from ${source}`);
    }
  });

  for (const file of recordingsOf(project)) {
    const recording = readJson(join(project, 'recordings', file));
    test(`${name}: recording ${file} follows the schema`, () => {
      assert.deepEqual(validate(recordingSchema, recording), []);
    });
    test(`${name}: recording ${file} passes`, async () => {
      assert.deepEqual(await runRecording(project, recording), []);
    });
  }
}

for (const project of PROJECTS.slice(1)) {
  test(`${basename(project)}: recordings cover first run, follow-up, empty result, malformed items and a 404`, () => {
    const files = recordingsOf(project).map((file) => file.replace(/\.json$/u, ''));
    for (const required of REQUIRED_RECORDINGS) assert.ok(files.includes(required), `${required}.json`);
  });
}

test('the plugins folder holds exactly the two reference plugins', () => {
  assert.deepEqual(readdirSync(PLUGINS, { withFileTypes: true }).filter((entry) => entry.isDirectory() && entry.name !== 'packages').map((entry) => entry.name).sort(), ['github', 'hacker-news']);
});

const template = readJson(join(KIT, 'template', 'manifest.json'));
const refused = (mutate) => {
  const copy = clone(template);
  mutate(copy);
  return validate(manifestSchema, copy).length > 0;
};

test('the manifest schema refuses what the design forbids', () => {
  const route = (extra) => ({ name: 'x', method: 'GET', host: 'example.org', path: '/x', ...extra });
  const cases = {
    'format 2': (m) => { m.format = 2; },
    'type language': (m) => { m.type = 'language'; },
    'unknown property': (m) => { m.extra = 1; },
    'id too short': (m) => { m.id = 'ab'; },
    'id with capital': (m) => { m.id = 'Example'; },
    'id with underscore': (m) => { m.id = 'my_plugin'; },
    'version two parts': (m) => { m.version = '1.0'; },
    'html in name': (m) => { m.name = '<b>x</b>'; },
    'name over 60': (m) => { m.name = 'x'.repeat(61); },
    'description over 300': (m) => { m.description = 'x'.repeat(301); },
    'label over 80': (m) => { m.fields[0].label = 'x'.repeat(81); },
    'help over 400': (m) => { m.fields[0].help = 'x'.repeat(401); },
    'nine fields': (m) => { m.fields = Array.from({ length: 9 }, (_, index) => ({ key: `f${index}`, type: 'text', label: 'x' })); },
    'field type number': (m) => { m.fields[0].type = 'number'; },
    '21 routes': (m) => { m.routes = Array.from({ length: 21 }, (_, index) => route({ name: `r${index}` })); },
    'no routes': (m) => { m.routes = []; },
    'method PUT': (m) => { m.routes[0] = route({ method: 'PUT' }); },
    'POST without reason': (m) => { m.routes[0] = route({ method: 'POST', body: [] }); },
    'POST with query': (m) => { m.routes[0] = route({ method: 'POST', reason: 'reads', query: ['a'] }); },
    'host field with maxLength': (m) => { m.fields[0].maxLength = 10; },
    'text with leading space': (m) => { m.name = ' x'; },
    'text with a control character': (m) => { m.description = 'a\u0001b'; },
    'version with seven digits': (m) => { m.version = '1.0.1234567'; },
    'field key with a capital first letter': (m) => { m.fields[1].key = 'Token'; },
    'body key with a dash': (m) => { m.routes[0] = route({ method: 'POST', reason: 'reads', body: ['a-b'] }); },
    'auth header Accept': (m) => { m.auth = { token: { type: 'header', header: 'Accept', secret: 'token' } }; },
    'auth header If-Match': (m) => { m.auth = { token: { type: 'header', header: 'If-Match', secret: 'token' } }; },
    'path with an empty segment': (m) => { m.routes[0] = route({ path: '/a//b' }); },
    'path of a root slash only': (m) => { m.routes[0] = route({ path: '/' }); },
    'path with 17 segments': (m) => { m.routes[0] = route({ path: '/a'.repeat(17) }); },
    'homepage with user information': (m) => { m.homepage = 'https://user@example.org'; },    'GET with body': (m) => { m.routes[0] = route({ body: ['a'] }); },
    'GET with reason': (m) => { m.routes[0] = route({ reason: 'x' }); },
    'host with port': (m) => { m.routes[0] = route({ host: 'example.org:8080' }); },
    'host an address': (m) => { m.routes[0] = route({ host: '10.0.0.1' }); },
    'host without a dot': (m) => { m.routes[0] = route({ host: 'localhost' }); },
    'host with a digit-only top level': (m) => { m.routes[0] = route({ host: 'example.org1' }); },
    'host of an IP address': (m) => { m.routes[0] = route({ host: '10.0.0.1' }); },
    'host ending in local': (m) => { m.routes[0] = route({ host: 'printer.local' }); },
    'host ending in home.arpa': (m) => { m.routes[0] = route({ host: 'nas.home.arpa' }); },
    'host with a leading dash': (m) => { m.routes[0] = route({ host: '-a.example.org' }); },
    'openLink with a reserved host': (m) => { m.openLink = 'https://printer.local/{id}'; },
    'host in capitals': (m) => { m.routes[0] = route({ host: 'Example.org' }); },
    'host with a path': (m) => { m.routes[0] = route({ host: 'example.org/x' }); },
    'path without slash': (m) => { m.routes[0] = route({ path: 'x' }); },
    'path with dot dot': (m) => { m.routes[0] = route({ path: '/a/../b' }); },
    'path with query': (m) => { m.routes[0] = route({ path: '/a?b=1' }); },
    'path placeholder in the middle of a segment': (m) => { m.routes[0] = route({ path: '/a{id}b' }); },
    'duplicate query key': (m) => { m.routes[0] = route({ query: ['a', 'a'] }); },
    'auth type cookie': (m) => { m.auth = { token: { type: 'cookie', secret: 'token' } }; },
    'auth header Host': (m) => { m.auth = { token: { type: 'header', header: 'Host', secret: 'token' } }; },
    'auth header content-type': (m) => { m.auth = { token: { type: 'header', header: 'Content-Type', secret: 'token' } }; },
    'auth header cookie lower case': (m) => { m.auth = { token: { type: 'header', header: 'cookie', secret: 'token' } }; },
    'auth without secret': (m) => { m.auth = { token: { type: 'bearer' } }; },
    'auth basic without user': (m) => { m.auth = { token: { type: 'basic', secret: 'token' } }; },
    'openLink http': (m) => { m.openLink = 'http://example.org/{id}'; },
    'openLink with a script scheme': (m) => { m.openLink = 'javascript:alert(1)'; },
    'openLink with the placeholder server in the path': (m) => { m.openLink = 'https://example.org/{server}'; },
    'homepage http': (m) => { m.homepage = 'http://example.org'; },
    'minAuditusApi 2': (m) => { m.minAuditusApi = 2; },
  };
  const accepted = Object.entries(cases).filter(([, mutate]) => !refused(mutate)).map(([label]) => label);
  assert.deepEqual(accepted, [], 'these broken manifests were accepted');
});

test('the manifest schema accepts a header credential, a basic credential, a body credential and a POST route', () => {
  const manifest = clone(template);
  manifest.auth = {
    token: { type: 'bearer', secret: 'token' },
    key: { type: 'header', header: 'X-Api-Key', prefix: 'Key ', secret: 'token' },
    login: { type: 'basic', user: 'name', secret: 'token' },
    inBody: { type: 'body', key: 'api_key', secret: 'token' },
  };
  manifest.fields.push({ key: 'name', type: 'text', label: 'User' });
  manifest.routes.push({ name: 'list', method: 'POST', host: '{server}', path: '/api/list/{id}', body: ['limit'], auth: 'inBody', reason: 'The API reads by POST' });
  assert.deepEqual(validate(manifestSchema, manifest), []);
  assert.deepEqual(lintManifest(manifest), []);
});

test('the manifest schema accepts what the host accepts', () => {
  const accepted = (mutate) => {
    const copy = clone(template);
    mutate(copy);
    return validate(manifestSchema, copy);
  };
  assert.deepEqual(accepted((m) => { delete m.author; delete m.description; }), []);
  assert.deepEqual(accepted((m) => { m.fields.push({ key: 'my_key', type: 'text', label: 'A' }); }), []);
  assert.deepEqual(accepted((m) => { m.routes.push({ name: 'my-route_2', method: 'POST', host: 'a-b.example.org', path: '/x/{id}.json', reason: 'reads' }); }), []);
  assert.deepEqual(accepted((m) => { m.routes.push({ name: 'idn', method: 'GET', host: 'xn--bcher-kva.example', path: '/x' }); }), []);
  assert.deepEqual(accepted((m) => { m.openLink = 'https://example.org/path.local?x={id}&c={conversation}'; }), []);
});

test('the script lint finds a template literal with an expression and nothing else', () => {
  const found = (code) => lintScript(code).length > 0;
  assert.ok(found('const a = `x${y}`;'));
  assert.ok(found('const a = tag`x${y}`;'));
  assert.ok(found('const a = tag`plain`;'));
  assert.ok(found('const a = f(1)`plain`;'));
  assert.ok(!found('function f() { return `plain`; }'));
  assert.ok(found('const a = `${`inner ${b}`}`;'));
  assert.ok(found('const re = /a/g;\nconst a = `x ${y} z`;'));
  assert.ok(lintScript('const a = 1;\n\nconst b = `x ${y}`;')[0].includes('line 3'));
  assert.ok(lintScript('const a = `x ${y}`;')[0].includes('npm run build'));
  assert.ok(!found('const a = `plain text`;'));
  assert.ok(!found("const a = '${y}' + \"\\`${z}\";"));
  assert.ok(!found('// `${y}`\n/* `${y}` */ const a = 1 / 2 / 3;'));
  assert.ok(!found('const re = /`${y}/; const b = a / 2;'));
});

test('the cross rules refuse what a schema cannot see', () => {
  const broken = (mutate) => {
    const copy = clone(template);
    mutate(copy);
    return lintManifest(copy).length > 0;
  };
  assert.ok(broken((m) => { m.routes[0].auth = 'missing'; }));
  assert.ok(broken((m) => { m.auth.token.secret = 'server'; }));
  assert.ok(broken((m) => { m.fields.push({ key: 'second', type: 'host', label: 'x' }); }));
  assert.ok(broken((m) => { m.fields.push({ key: 'server', type: 'text', label: 'x' }); }));
  assert.ok(broken((m) => { m.routes[0].host = '{other}'; }));
  assert.ok(broken((m) => { m.openLink = 'https://{other}/x'; }));
  assert.ok(broken((m) => { m.routes.push(clone(m.routes[0])); }));
  assert.ok(broken((m) => { m.routes[0].path = '/a/{x}/{x}'; }));
  assert.ok(broken((m) => { m.auth.token = { type: 'body', key: 'k', secret: 'token' }; }));
});

const CASES = join(KIT, 'manifest-cases');
const caseFiles = readdirSync(CASES).filter((file) => file.endsWith('.json')).sort();

test('the shared manifest cases hold every refusal word of the host and a valid case', () => {
  const verdicts = new Set(caseFiles.map((file) => readJson(join(CASES, file)).verdict));
  for (const word of ['valid', 'manifestInvalid', 'formatUnsupported', 'typeLanguage', 'typeUnknown', 'apiTooNew', 'invalidId', 'invalidVersion', 'invalidText', 'invalidField', 'invalidRoute', 'invalidHost', 'invalidAuth', 'invalidOpenLink']) {
    assert.ok(verdicts.has(word), `no case with the verdict ${word}`);
  }
});

for (const file of caseFiles) {
  test(`manifest case ${file.replace(/\.json$/u, '')}: the schema and the cross rules give the verdict of the host`, () => {
    const { verdict, kit, manifest } = readJson(join(CASES, file));
    const shape = validate(manifestSchema, manifest);
    const errors = shape.length > 0 ? shape : lintManifest(manifest);
    const expected = kit ?? verdict;
    assert.equal(errors.length === 0, expected === 'valid', `expected ${expected}, got: ${errors.join('; ') || 'valid'}`);
  });
}

test('the recording schema refuses broken recordings', () => {
  const sample = readJson(join(KIT, 'template', 'recordings', 'read-first-run.json'));
  const refusedRecording = (mutate) => {
    const copy = clone(sample);
    mutate(copy);
    return validate(recordingSchema, copy).length > 0;
  };
  assert.ok(refusedRecording((r) => { r.format = 2; }));
  assert.ok(refusedRecording((r) => { r.entry = 'write'; }));
  assert.ok(refusedRecording((r) => { r.nowUtc = 'yesterday'; }));
  assert.ok(refusedRecording((r) => { r.id = 'x'; }));
  assert.ok(refusedRecording((r) => { r.entry = 'readOne'; }));
  assert.ok(refusedRecording((r) => { r.stateJson = {}; r.state = 'x'; }));
  assert.ok(refusedRecording((r) => { r.expect = {}; }));
  assert.ok(refusedRecording((r) => { r.expect = { result: null, error: 'pluginFailed' }; }));
  assert.ok(refusedRecording((r) => { r.expect = { error: 'boom' }; }));
  assert.ok(refusedRecording((r) => { r.calls[0].answer = {}; }));
  assert.ok(refusedRecording((r) => { r.calls[0].route = 'Not-A-Route'; }));
  assert.ok(refusedRecording((r) => { r.calls = Array.from({ length: 21 }, () => r.calls[0]); }));
  assert.ok(refusedRecording((r) => { r.maxMessages = 101; }));
});

const misbehaving = async (mode, expectation, extra = {}, options = {}) => {
  const recording = {
    format: 1, description: mode, entry: 'read', settings: { mode }, account: { userId: 'u', userName: 'u' }, state: null,
    nowUtc: '2026-12-15T10:00:00Z', sinceUtc: '2026-12-08T10:00:00Z', calls: [], expect: expectation, ...extra,
  };
  return runRecording(FIXTURE, recording, { bundle: join(FIXTURE, 'plugin.js'), ...options });
};
const ended = (code) => ({ error: code });
const okResult = (state) => ({ result: { messages: [], state, complete: true } });
const PING = { route: 'ping', path: { id: '1' }, answer: { status: 200, json: null } };

test('the replay refuses an undeclared route, a bad path value and an undeclared query key', async () => {
  for (const mode of ['undeclared', 'badpath', 'badquery']) {
    const failures = await misbehaving(mode, ended('pluginFailed'));
    assert.ok(failures.some((failure) => failure.includes('call 1')), `${mode}: ${failures.join('; ')}`);
  }
});

test('the 21st call ends the run with pluginFailed', async () => {
  const calls = Array.from({ length: 20 }, () => PING);
  assert.deepEqual(await misbehaving('many', ended('pluginFailed'), { calls }), []);
});

test('a status of 401, 429, 500 or 302 ends the run in the host even when the script catches the error', async () => {
  const cases = [[401, 'signInRequired'], [429, 'pluginRateLimited'], [500, 'pluginUnavailable'], [302, 'pluginUnavailable']];
  for (const [status, code] of cases) {
    const calls = [{ ...PING, answer: { status, json: null } }];
    assert.deepEqual(await misbehaving('catch', ended(code), { calls }), [], `${status}`);
  }
  for (const status of [200, 403, 404]) {
    const calls = [{ ...PING, answer: { status, json: null } }];
    assert.deepEqual(await misbehaving('catch', okResult(null), { calls }), [], `${status} reaches the script`);
  }
});

test('the script has no fetch, process, console, require, timers or URL, no eval, and a frozen ctx', async () => {
  assert.deepEqual(await misbehaving('globals', okResult('undefined,undefined,undefined,undefined,undefined,undefined')), []);
  assert.deepEqual(await misbehaving('eval', ended('pluginFailed')), []);
  assert.deepEqual(await misbehaving('frozen', ended('pluginFailed')), []);
});

test('an endless loop ends with pluginTimeLimit', async () => {
  assert.deepEqual(await misbehaving('loop', ended('pluginTimeLimit'), {}, { timeoutMs: 300 }), []);
});

test('malformed messages and oversized state are reported', async () => {
  for (const [mode, text] of [['future', 'future'], ['badid', 'invalid id'], ['longid', '98'], ['bigstate', 'state']]) {
    const failures = await misbehaving(mode, { result: { messages: [], state: null, complete: true } });
    assert.ok(failures.some((failure) => failure.includes(text)), `${mode}: ${failures.join('; ')}`);
  }
});

test('a recording that holds a secret field, an unknown field or a missing call fails', async () => {
  const withSecret = await misbehaving('none', okResult(null), { settings: { mode: 'none', token: 'abc' } });
  assert.ok(withSecret.some((failure) => failure.includes('secret')));
  const withUnknown = await misbehaving('none', okResult(null), { settings: { mode: 'none', other: 'x' } });
  assert.ok(withUnknown.some((failure) => failure.includes('unknown field')));
  const unused = await misbehaving('none', okResult(null), { calls: [PING] });
  assert.ok(unused.some((failure) => failure.includes('never made')));
});

test('a call that differs from the recording is reported', async () => {
  const template = readJson(join(KIT, 'template', 'recordings', 'read-first-run.json'));
  const swapped = clone(template);
  swapped.calls[0].query.limit = 49;
  const failures = await runRecording(join(KIT, 'template'), swapped);
  assert.ok(failures.some((failure) => failure.includes('not in the recording')));
});

test('htmlToText of the replay handles paragraphs, line breaks, script, entities and hostile markup', async () => {
  const { htmlToText } = await import('./replay.mjs');
  assert.equal(htmlToText('Thanks.<p>Tell you'), 'Thanks.\n\nTell you');
  assert.equal(htmlToText('a<br>b'), 'a\nb');
  assert.equal(htmlToText('a<script>alert(1)</script>b<style>p{}</style>c'), 'abc');
  assert.equal(htmlToText('it&#x27;s &quot;fine&quot; &gt; ok'), 'it\'s "fine" > ok');
  assert.equal(htmlToText('See <a href="https://example.org/x" rel="nofollow">example.org/x</a> and <i>this</i>'), 'See example.org/x and this');
  const started = Date.now();
  const hostile = htmlToText('<img src=x onerror=alert(1)><p>visible<b><unclosed' + '<span><i>'.repeat(5000));
  assert.ok(Date.now() - started < 2000);
  assert.ok(hostile.includes('visible') && !hostile.includes('onerror'));
});
