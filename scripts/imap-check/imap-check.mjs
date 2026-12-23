// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads invented mails through the real IMAP path: starts the built Auditus against the mail server of setup.sh, with certificate
 * checks fully on (Auditus only gets the test authority as its trusted authority, by SSL_CERT_FILE), and checks what arrives. The
 * language model is a fixed answer inside this script; no key and no real mail. A relay breaks the connection inside a large mail, to
 * see that nothing is lost. Prints results only.
 * @param work - first argument: the work folder of setup.sh
 * @param dll - second argument: the built CogiArt.Auditus.Api.dll
 * @param contentRoot - third argument: the project folder of the API
 * Environment: MAIL_PASSWORD, CRL_PORT, DATABASE (connection string), PGURL (the same database for psql).
 */

import { execFileSync, spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { closeSync, existsSync, mkdirSync, openSync, readdirSync, readFileSync, utimesSync, writeFileSync } from 'node:fs';
import http from 'node:http';
import net from 'node:net';
import path from 'node:path';
import tls from 'node:tls';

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
const AttachmentMailbox = 'attachments';
const RelayAddress = '127.0.0.2';
const RelayPort = 5294;
const AttachmentBytes = 3 * 1024 * 1024;
const CutAfterBytes = 1024 * 1024;
const KillAfterMs = 10_000;
const Markers = ['ERSTEMAIL', 'ZWEITEMAIL', 'DRITTEMAIL', 'VIERTEMAIL', 'FUENFTEMAIL', 'SECHSTEMAIL'];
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
  const marker = Markers.find((candidate) => text.includes(candidate)) ?? 'UNBEKANNT';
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

/** The certificates each address really serves, seen by a client other than Auditus: so a refusal below has the claimed reason. */
function certificateProblem(host) {
  const authority = path.join(work, 'pki', 'trusted');
  const trust = { ca: readFileSync(path.join(authority, 'ca.pem')), crl: readFileSync(path.join(authority, 'ca.crl.pem')) };
  return new Promise((resolve, reject) => {
    const socket = tls.connect({ host, port: ImapsPort, servername: host, ...trust, rejectUnauthorized: false }, () => {
      const error = socket.authorizationError;
      socket.destroy();
      resolve(error ? (error.code ?? String(error)) : 'none');
    });
    socket.on('error', reject);
  });
}

function startTlsProblem(host) {
  const args = ['s_client', '-starttls', 'imap', '-connect', `${host}:${StartTlsPort}`, '-servername', host, '-CAfile', path.join(work, 'pki', 'trusted', 'ca.pem')];
  return /Verify return code: (\d+)/.exec(execFileSync('openssl', args, { input: '', encoding: 'utf8', stdio: ['pipe', 'pipe', 'ignore'] }))?.[1];
}

/** Passes the encrypted bytes on unread and, when armed, breaks the connection in the middle of a large mail. */
const relay = { cut: null, cuts: 0 };
function startRelay() {
  return new Promise((resolve) => {
    const server = net.createServer((client) => {
      const upstream = net.connect(ImapsPort, RelayAddress);
      let received = 0;
      upstream.on('data', (chunk) => {
        received += chunk.length;
        if (relay.cut && received > CutAfterBytes) {
          relay.cuts++;
          if (relay.cut === 'reset') client.resetAndDestroy();
          else client.destroy();
          upstream.destroy();
          return;
        }
        if (!client.write(chunk)) {
          upstream.pause();
          client.once('drain', () => upstream.resume());
        }
      });
      client.on('data', (chunk) => upstream.write(chunk));
      for (const [from, to] of [[client, upstream], [upstream, client]]) {
        from.on('error', () => to.destroy());
        from.on('close', () => to.destroy());
      }
    });
    server.listen(RelayPort, RelayAddress, () => resolve(server));
  });
}

const mailFiles = (mailbox, part) => {
  const folder = path.join(work, 'mail', mailbox, part);
  return existsSync(folder) ? readdirSync(folder) : [];
};

let delivered = 0;
function deliver(lines, { ageDays = 0, mailbox = Mailbox } = {}) {
  const folder = path.join(work, 'mail', mailbox);
  for (const part of ['new', 'cur', 'tmp']) mkdirSync(path.join(folder, part), { recursive: true });
  const when = new Date(Date.now() - ageDays * DayMs);
  const file = path.join(folder, 'new', `${Math.floor(when.getTime() / 1000)}.M${String(++delivered).padStart(6, '0')}P1.check`);
  const head = [`Date: ${when.toUTCString().replace('GMT', '+0000')}`, `Message-ID: <check-${delivered}@example.org>`, `To: ${mailbox}@example.com`, 'MIME-Version: 1.0'];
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

const base64Lines = (buffer) => buffer.toString('base64').match(/.{1,76}/g);
const attachmentHead = (type, name) => ['--teil', `Content-Type: ${type}; name="${name}"`, `Content-Disposition: attachment; filename="${name}"`];
const attachmentMail = (marker, text) => [
  'From: Petra Musterfeld <petra@example.net>', `Subject: ${marker} Unterlagen`, 'Content-Type: multipart/mixed; boundary="teil"', '',
  ...(text ? ['--teil', 'Content-Type: text/plain; charset=utf-8', 'Content-Transfer-Encoding: base64', '', base64Text(text)] : []),
  ...attachmentHead('application/pdf', 'plan.pdf'), 'Content-Transfer-Encoding: base64', '',
  ...base64Lines(text ? Buffer.concat([Buffer.from('ANHANGPDF '), randomBytes(AttachmentBytes)]) : Buffer.from('ANHANGPDF')),
  ...attachmentHead('text/plain', 'notiz.txt'), '', 'ANHANGTEXT Dieser Text steht nur im Anhang.',
  ...attachmentHead('message/rfc822', 'weiter.eml'), '', 'From: Dritte Person <dritte@example.net>', 'Subject: ANHANGMAIL', '', 'ANHANGMAIL Text der angehaengten Mail.',
  '--teil--',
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

async function accountOf(user) {
  return (await api('GET', '/api/source-accounts')).find((account) => account.userName === user);
}

const promptsWith = (marker) => prompts.filter((text) => text.includes(marker)).length;

async function runWithAttachments() {
  const mailbox = AttachmentMailbox;
  deliver(plainMail('VIERTEMAIL', 'VIERTEMAIL Kurze Frage vor der grossen Mail, bitte um Antwort.'), { mailbox });
  deliver(attachmentMail('FUENFTEMAIL', 'FUENFTEMAIL Anbei die Pläne, bitte bis Montag prüfen.'), { mailbox });
  deliver(attachmentMail('SECHSTEMAIL', ''), { mailbox });
  const account = await testAccount({ host: GoodHost, port: RelayPort, user: mailbox });
  check(account.result.ok && account.result.messageCount === 3, `mailbox with attachments connects, messages: ${account.result.messageCount} (${account.result.kind})`);

  for (const [index, cut] of ['close', 'reset'].entries()) {
    relay.cut = cut;
    const broken = await api('POST', '/api/pipeline/run');
    const state = await accountOf(mailbox);
    check(relay.cuts === index + 1, `the connection really broke inside the large mail (${cut})`);
    check(broken.fetched === 0 && broken.distilled === 0 && Boolean(state.lastError), `broken read (${cut}) makes no note and is shown on the account: ${state.lastError}`);
    check(!(await accountOf(Mailbox)).lastError, 'the other mailbox is not affected');
  }
  check(promptsWith('VIERTEMAIL') === 0, 'nothing of a broken read reaches the model');

  relay.cut = null;
  const whole = await api('POST', '/api/pipeline/run');
  check(whole.fetched === 3 && whole.distilled === 3 && whole.failed === 0, `the next read brings every mail: fetched ${whole.fetched}, notes ${whole.distilled}, failed ${whole.failed}`);
  check(!(await accountOf(mailbox)).lastError, 'the error on the account is gone');
  const again = await api('POST', '/api/pipeline/run');
  check(again.fetched === 0 && !(await accountOf(mailbox)).lastError, `nothing is read twice after the break: fetched ${again.fetched}`);
  check(['VIERTEMAIL', 'FUENFTEMAIL', 'SECHSTEMAIL'].every((marker) => promptsWith(marker) === 1), 'every mail went to the model exactly once');
  check(prompts.some((text) => text.includes('Anbei die Pläne, bitte bis Montag prüfen')), 'the text next to an attachment reaches the model');
  check(['ANHANGPDF', Buffer.from('ANHANGPDF').toString('base64'), 'ANHANGTEXT', 'ANHANGMAIL'].every((word) => promptsWith(word) === 0), 'no content of an attachment reaches the model');
}

async function run() {
  const served = { [GoodHost]: 'none', 'wrong-name.test': 'ERR_TLS_CERT_ALTNAME_INVALID', 'unknown-authority.test': 'UNABLE_TO_VERIFY_LEAF_SIGNATURE', 'expired.test': 'CERT_HAS_EXPIRED', 'revoked.test': 'CERT_REVOKED' };
  for (const [host, expected] of Object.entries(served)) {
    const found = await certificateProblem(host);
    check(found === expected, `test server: ${host} serves the intended certificate, problem: ${found}`);
  }
  const code = startTlsProblem('unknown-authority.test');
  check(code === '20' || code === '21', `test server: unknown authority on STARTTLS, OpenSSL code ${code}`);
  check(startTlsProblem(GoodHost) === '0', 'test server: good certificate on STARTTLS');


  deliver(plainMail('ERSTEMAIL', 'ERSTEMAIL Grüezi, haben Sie nächste Woche Zeit für die Wärmepumpe?'));
  deliver(alternativeMail('ZWEITEMAIL'));
  deliver(plainMail('ALTEMAIL', 'ALTEMAIL Diese Mail ist zu alt.'), { ageDays: OldMailAgeDays });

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
  check(second.fetched === 0 && second.distilled === 0 && !(await accountOf(Mailbox)).lastError, `second pass reads nothing twice: fetched ${second.fetched}`);
  deliver(plainMail('DRITTEMAIL', 'DRITTEMAIL Noch eine Frage zur Rechnung, bitte um Antwort.'));
  const third = await api('POST', '/api/pipeline/run');
  check(third.fetched === 1 && third.distilled === 1, `new mail is found: fetched ${third.fetched}, notes ${third.distilled}`);

  const stored = await accountOf(Mailbox);
  check(!stored.lastError && Boolean(stored.lastSyncUtc), 'the account shows a successful read and no error');

  await runWithAttachments();

  const { items } = await api('GET', '/api/notes?sort=Received&pageSize=100');
  check(items.length === Markers.length, `notes in the list: ${items.length}`);
  check(items.some((item) => item.subject === 'ERSTEMAIL Anfrage für Zürich'), 'an encoded subject is shown decoded');

  const kept = [Mailbox, AttachmentMailbox].map((mailbox) => mailFiles(mailbox, 'new').length + mailFiles(mailbox, 'cur').length);
  check(kept.join() === '4,3', `every mail is still in its mailbox: ${kept.join(' and ')}`);
  check([Mailbox, AttachmentMailbox].every((mailbox) => mailFiles(mailbox, 'cur').length === 0), 'the mailboxes were only opened for reading: no mail was marked or even moved out of "new"');

  const rows = execFileSync('psql', [databaseUrl, '-At', '-c', "select database_to_xml(true, false, '')"], { encoding: 'utf8', maxBuffer: 256 * 1024 * 1024 });
  const secrets = [mailPassword, ownerPassword].flatMap((secret) => [secret, Buffer.from(secret).toString('base64'), Buffer.from(secret).toString('hex')]);
  const log = readFileSync(apiLogFile, 'utf8');
  check(rows.includes(GoodHost) && !secrets.some((secret) => rows.includes(secret)), 'no password is readable in any table');
  check(log.length > 0 && !secrets.some((secret) => log.includes(secret)), 'no password is in the log');
}

const crl = readFileSync(path.join(work, 'pki', 'trusted', 'ca.crl'));
const servers = [
  await serve(ModelPort, answerModel),
  await serve(crlPort, (request, response) => {
    revocationListReads++;
    response.writeHead(200, { 'content-type': 'application/pkix-crl' }).end(crl);
  }),
  await startRelay(),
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
  setTimeout(() => auditus.kill('SIGKILL'), KillAfterMs).unref();
  for (const server of servers) server.close();
  servers.forEach((server) => server.closeAllConnections?.());
  closeSync(logHandle);
}

console.log(failures ? `${failures} check(s) failed` : 'all checks passed');
process.exitCode = failures ? 1 : 0;
