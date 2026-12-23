// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads invented mails through the real IMAP path: starts the built Auditus against the mail server of setup.sh, with certificate
 * checks fully on (Auditus only gets the test authority as its trusted authority, by SSL_CERT_FILE), and checks what arrives. The
 * language model is a fixed answer inside this script; no key, no outside connection, no real mail. Prints results only.
 * @param work - first argument: the work folder of setup.sh
 * @param dll - second argument: the built CogiArt.Auditus.Api.dll
 * @param contentRoot - third argument: the project folder of the API
 * Environment: MAIL_PASSWORD, CRL_PORT, DATABASE (connection string), PGURL (the same database for psql).
 */

import { execFileSync, spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { closeSync, mkdirSync, openSync, readdirSync, readFileSync, utimesSync, writeFileSync } from 'node:fs';
import http from 'node:http';
import path from 'node:path';

const [work, dll, contentRoot] = process.argv.slice(2);
const { MAIL_PASSWORD: mailPassword, CRL_PORT: crlPort, DATABASE: database, PGURL: databaseUrl } = process.env;
const ApiBase = 'http://127.0.0.1:5290';
const ModelPort = 5291;
const UnusedSpeechUrl = 'http://127.0.0.1:5292/';
const ModelId = 'imap-check';
const HealthTimeoutMs = 120_000;
const RequestTimeoutMs = 90_000;
const OldMailAgeDays = 30;
const DayMs = 86_400_000;
const Mailbox = 'invented';
const GoodHost = 'mail.test';
const ImapsPort = 993;
const StartTlsPort = 143;
const apiLogFile = path.join(work, 'auditus.log');
const ownerPassword = randomBytes(24).toString('base64url');

const prompts = [];
let revocationListReads = 0;
let failures = 0;
let cookie = '';

function check(condition, text) {
  console.log(`${condition ? 'PASS' : 'FAIL'}  ${text}`);
  if (!condition) failures++;
}

function serve(port, handle) {
  return new Promise((resolve) => {
    const server = http.createServer(handle).listen(Number(port), '127.0.0.1', () => resolve(server));
  });
}

const note = (topic) =>
  JSON.stringify({
    topic, gist: `${topic}: invented note of the IMAP check.`, expectedAction: 'Answer.', deadline: null, importance: 4,
    reason: 'A personal request.', kind: 'Request', language: 'de',
  });

async function answerModel(request, response) {
  const parts = [];
  for await (const part of request) parts.push(part);
  const reply = (value) => response.writeHead(200, { 'content-type': 'application/json' }).end(JSON.stringify(value));
  if (request.url.endsWith('/models')) return reply({ object: 'list', data: [{ id: ModelId, object: 'model' }] });
  const body = JSON.parse(Buffer.concat(parts).toString('utf8') || '{}');
  const text = (body.messages ?? []).map((message) => (typeof message.content === 'string' ? message.content : JSON.stringify(message.content))).join('\n');
  prompts.push(text);
  const marker = ['ERSTEMAIL', 'ZWEITEMAIL', 'DRITTEMAIL'].find((candidate) => text.includes(candidate)) ?? 'UNBEKANNT';
  const message = { role: 'assistant', content: note(marker) };
  return reply({
    id: 'check', object: 'chat.completion', created: Math.floor(Date.now() / 1000), model: ModelId,
    choices: [{ index: 0, message, finish_reason: 'stop' }], usage: { prompt_tokens: 10, completion_tokens: 10, total_tokens: 20 },
  });
}

async function api(method, route, body, expected = [200, 201, 204]) {
  const response = await fetch(ApiBase + route, {
    method,
    headers: { 'X-Auditus-Request': '1', origin: ApiBase, ...(cookie ? { cookie } : {}), ...(body ? { 'content-type': 'application/json' } : {}) },
    body: body ? JSON.stringify(body) : undefined,
    signal: AbortSignal.timeout(RequestTimeoutMs),
  });
  const set = response.headers.getSetCookie().map((value) => value.split(';')[0]);
  if (set.length) cookie = set.join('; ');
  const text = await response.text();
  if (!expected.includes(response.status)) throw new Error(`${method} ${route} answered ${response.status}`);
  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
}

async function waitForHealth(child) {
  const end = Date.now() + HealthTimeoutMs;
  while (Date.now() < end) {
    if (child.exitCode !== null) throw new Error(`Auditus stopped with code ${child.exitCode}`);
    try {
      if ((await fetch(`${ApiBase}/health`)).ok) return;
    } catch {
      // not listening yet
    }
    await new Promise((resolve) => setTimeout(resolve, 1000));
  }
  throw new Error('Auditus did not become healthy');
}

let delivered = 0;
function deliver(lines, ageDays = 0) {
  const folder = path.join(work, 'mail', Mailbox);
  for (const part of ['new', 'cur', 'tmp']) mkdirSync(path.join(folder, part), { recursive: true });
  const when = new Date(Date.now() - ageDays * DayMs);
  const file = path.join(folder, 'new', `${Math.floor(when.getTime() / 1000)}.M${++delivered}P1.check`);
  const head = [`Date: ${when.toUTCString().replace('GMT', '+0000')}`, `Message-ID: <check-${delivered}@example.org>`, `To: ${Mailbox}@example.com`, 'MIME-Version: 1.0'];
  writeFileSync(file, Buffer.from([...head, ...lines].join('\r\n') + '\r\n', 'latin1'));
  utimesSync(file, when, when);
}

const base64Text = (text) => Buffer.from(text, 'utf8').toString('base64');
const plainMail = (marker, text) => [
  `From: =?UTF-8?B?${base64Text('Jörg Mustermann')}?= <joerg@example.org>`, `Subject: =?UTF-8?B?${base64Text(`${marker} Anfrage für Zürich`)}?=`,
  'Content-Type: text/plain; charset=utf-8', 'Content-Transfer-Encoding: base64', '', base64Text(text),
];
const alternativeMail = (marker) => [
  'From: Petra Musterfeld <petra@example.net>', `Subject: ${marker} Offerte`, 'Content-Type: multipart/alternative; boundary="teil"', '',
  '--teil', 'Content-Type: text/plain; charset=iso-8859-1', 'Content-Transfer-Encoding: quoted-printable', '', `${marker} K=F6nnen Sie die T=FCre bis Freitag pr=FCfen?`,
  '--teil', 'Content-Type: text/html; charset=iso-8859-1', '', `<p>${marker} HTML</p>`, '--teil--',
];

async function testAccount({ host, port = ImapsPort, useSsl = true, password = mailPassword, user = Mailbox }) {
  const id = await api('POST', '/api/source-accounts', { displayName: 'IMAP check', host, port, useSsl, userName: user, password });
  const result = await api('POST', `/api/source-accounts/${id}/test`);
  return { id, result };
}

async function refused(text, kind, account) {
  const { id, result } = await testAccount(account);
  check(result.ok === false && result.kind === kind, `${text}: ${result.kind}`);
  await api('DELETE', `/api/source-accounts/${id}`);
}

async function run() {
  deliver(plainMail('ERSTEMAIL', 'ERSTEMAIL Grüezi, haben Sie nächste Woche Zeit für die Wärmepumpe?'));
  deliver(alternativeMail('ZWEITEMAIL'));
  deliver(plainMail('ALTEMAIL', 'ALTEMAIL Diese Mail ist zu alt.'), OldMailAgeDays);

  await api('POST', '/api/session/setup', { password: ownerPassword });
  await api('POST', '/api/llm/providers', {
    providerId: 'imapcheck', providerName: 'IMAP check', requiresApiKey: false, baseUrl: `http://127.0.0.1:${ModelPort}/v1/`, isEnabled: true, priority: 1,
  });
  await api('POST', '/api/llm/models', { modelId: ModelId, modelName: ModelId, apiModelId: ModelId, providerId: 'imapcheck' });
  await api('PUT', `/api/llm/models/${ModelId}/enabled`, { isEnabled: true });
  await api('PUT', `/api/llm/models/${ModelId}/default`);

  await refused('certificate of another host is refused', 'TlsFailed', { host: 'wrong-name.test' });
  await refused('certificate of an unknown authority is refused', 'TlsFailed', { host: 'unknown-authority.test' });
  await refused('expired certificate is refused', 'TlsFailed', { host: 'expired.test' });
  await refused('revoked certificate is refused', 'TlsFailed', { host: 'revoked.test' });
  await refused('unknown authority is refused with STARTTLS too', 'TlsFailed', { host: 'unknown-authority.test', port: StartTlsPort, useSsl: false });
  await refused('wrong mailbox password is refused', 'AuthenticationFailed', { host: GoodHost, password: 'wrong', user: 'somebody' });
  check(revocationListReads > 0, 'the revocation list was read');

  const startTls = await testAccount({ host: GoodHost, port: StartTlsPort, useSsl: false });
  check(startTls.result.ok && startTls.result.messageCount === 3, `STARTTLS connects, messages: ${startTls.result.messageCount} (${startTls.result.kind})`);
  await api('DELETE', `/api/source-accounts/${startTls.id}`);
  const account = await testAccount({ host: GoodHost });
  check(account.result.ok && account.result.messageCount === 3, `TLS connects, messages: ${account.result.messageCount} (${account.result.kind})`);

  const first = await api('POST', '/api/pipeline/run');
  check(first.fetched === 2 && first.distilled === 2 && first.failed === 0, `first pass: fetched ${first.fetched}, notes ${first.distilled}, failed ${first.failed}; the old mail stays out`);
  check(prompts.some((text) => text.includes('nächste Woche') && text.includes('Wärmepumpe')), 'UTF-8 in base64 reaches the model decoded');
  check(prompts.some((text) => text.includes('Können Sie die Türe bis Freitag prüfen')), 'ISO-8859-1 in quoted-printable reaches the model decoded');
  check(!prompts.some((text) => text.includes('ALTEMAIL')), 'the old mail never reaches the model');

  const second = await api('POST', '/api/pipeline/run');
  check(second.fetched === 0 && second.distilled === 0, `second pass reads nothing twice: fetched ${second.fetched}`);
  deliver(plainMail('DRITTEMAIL', 'DRITTEMAIL Noch eine Frage zur Rechnung, bitte um Antwort.'));
  const third = await api('POST', '/api/pipeline/run');
  check(third.fetched === 1 && third.distilled === 1, `new mail is found: fetched ${third.fetched}, notes ${third.distilled}`);

  const { items } = await api('GET', '/api/notes?sort=Received&pageSize=100');
  check(items.length === 3, `notes in the list: ${items.length}`);
  check(items.some((item) => item.subject === 'ERSTEMAIL Anfrage für Zürich'), 'an encoded subject is shown decoded');

  const [stored] = await api('GET', '/api/source-accounts');
  check(!stored.lastError && Boolean(stored.lastSyncUtc), 'the account shows a successful read and no error');

  const files = ['new', 'cur'].flatMap((part) => readdirSync(path.join(work, 'mail', Mailbox, part)));
  check(files.length === 4, `every mail is still in the mailbox: ${files.length}`);
  check(files.every((file) => !/:2,.+/.test(file)), 'no mail was marked as read, answered or deleted');

  const rows = execFileSync('psql', [databaseUrl, '-At', '-c', 'select row_to_json(a) from source_account a'], { encoding: 'utf8' });
  const secrets = [mailPassword, Buffer.from(mailPassword).toString('base64'), ownerPassword];
  const log = readFileSync(apiLogFile, 'utf8');
  check(rows.includes(GoodHost) && !secrets.some((secret) => rows.includes(secret)), 'the mailbox password is not readable in the database');
  check(log.length > 0 && !secrets.some((secret) => log.includes(secret)), 'no password is in the log');
}

const crl = readFileSync(path.join(work, 'pki', 'trusted', 'ca.crl'));
const servers = [
  await serve(ModelPort, answerModel),
  await serve(crlPort, (request, response) => {
    revocationListReads++;
    response.writeHead(200, { 'content-type': 'application/pkix-crl' }).end(crl);
  }),
];
const logHandle = openSync(apiLogFile, 'w');
const auditus = spawn('dotnet', [
  dll, `--urls=${ApiBase}`, `--contentRoot=${contentRoot}`, `--ConnectionStrings:Default=${database}`, `--Security:KeyRingPath=${path.join(work, 'keyring')}`,
  '--Auditus:PollingEnabled=false', `--Auditus:Speech:LocalSttUrl=${UnusedSpeechUrl}`, '--Helpers:SupervisorEnabled=false', `--Helpers:DataPath=${path.join(work, 'helpers')}`,
], { stdio: ['ignore', logHandle, logHandle], env: { ...process.env, MAIL_PASSWORD: '', ASPNETCORE_ENVIRONMENT: 'E2E', SSL_CERT_FILE: path.join(work, 'pki', 'trusted', 'ca.pem') } });

try {
  await waitForHealth(auditus);
  await run();
} catch (error) {
  check(false, `stopped: ${error.message}`);
  const types = readFileSync(apiLogFile, 'utf8').match(/\b[A-Za-z.]+Exception\b/g) ?? [];
  console.log(`exception types in the log: ${[...new Set(types)].join(', ') || 'none'}`);
} finally {
  auditus.kill('SIGTERM');
  for (const server of servers) server.close();
  servers.forEach((server) => server.closeAllConnections());
  closeSync(logHandle);
}

console.log(failures ? `${failures} check(s) failed` : 'all checks passed');
process.exitCode = failures ? 1 : 0;
