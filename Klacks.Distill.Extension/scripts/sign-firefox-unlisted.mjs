// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Has addons.mozilla.org sign the Firefox store build as an unlisted add-on (npm run sign:firefox), for a lasting install in the
 * owner's Firefox outside the public listing. Needs the folders written by npm run build:store and the pinned web-ext of signing/
 * (npm ci --prefix signing). Uploads the AMO source ZIP with the add-on and puts the signed .xpi into store/signed/. The credentials
 * come only from the environment and go to web-ext only as WEB_EXT_API_KEY and WEB_EXT_API_SECRET, never as arguments: the child gets
 * no AMO_JWT_* variable and no other inherited WEB_EXT_* option (which could, for example, redirect the upload); missing credentials
 * end the run with a clear message and exit code 2. web-ext runs as a child of this Node with a fixed argument list and no shell.
 * @param AMO_JWT_ISSUER - Environment: the JWT issuer of the owner's AMO API credentials
 * @param AMO_JWT_SECRET - Environment: the JWT secret of the owner's AMO API credentials
 */
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const PROJECT_ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const STORE_FOLDER = join(PROJECT_ROOT, 'store');
const FIREFOX_FOLDER = join(STORE_FOLDER, 'firefox');
const SIGNED_FOLDER = join(STORE_FOLDER, 'signed');
const WEB_EXT = join(PROJECT_ROOT, 'signing', 'node_modules', 'web-ext', 'bin', 'web-ext.js');
const ISSUER_VARIABLE = 'AMO_JWT_ISSUER';
const SECRET_VARIABLE = 'AMO_JWT_SECRET';
const MISSING_EXIT_CODE = 2;
const SIGNED_EXTENSION = '.xpi';
const APPROVAL_TIMEOUT_MS = '1800000';
const SIGNING_ENVIRONMENT = 'distill-amo-signing';
const WEB_EXT_VARIABLE_PREFIX = 'WEB_EXT_';

function childEnvironment(apiKey, apiSecret) {
  const inherited = Object.entries(process.env).filter(
    ([name]) => name !== ISSUER_VARIABLE && name !== SECRET_VARIABLE && !name.toUpperCase().startsWith(WEB_EXT_VARIABLE_PREFIX),
  );
  return { ...Object.fromEntries(inherited), WEB_EXT_API_KEY: apiKey, WEB_EXT_API_SECRET: apiSecret };
}

function stop(message) {
  const prefix = process.env['GITHUB_ACTIONS'] === 'true' ? '::error::' : '';
  console.error(`${prefix}${message}`);
  process.exit(MISSING_EXIT_CODE);
}

const issuer = process.env[ISSUER_VARIABLE] ?? '';
const secret = process.env[SECRET_VARIABLE] ?? '';
const missing = [issuer.trim() === '' ? ISSUER_VARIABLE : '', secret.trim() === '' ? SECRET_VARIABLE : ''].filter((name) => name !== '');
if (missing.length > 0) {
  stop(
    `AMO signing skipped: ${missing.join(' and ')} not set. Create the API credentials on addons.mozilla.org (Developer Hub, ` +
      `"Manage API Keys") and store them as the environment secrets ${ISSUER_VARIABLE} and ${SECRET_VARIABLE} of the GitHub ` +
      `environment ${SIGNING_ENVIRONMENT} (locally: as environment variables); see docs/channel-vault.md.`,
  );
}

const version = JSON.parse(readFileSync(join(PROJECT_ROOT, 'package.json'), 'utf8')).version;
const sourceZip = join(STORE_FOLDER, `distill-channel-vault-${version}-firefox-source.zip`);
if (!existsSync(join(FIREFOX_FOLDER, 'manifest.json')) || !existsSync(sourceZip)) {
  stop(`No Firefox store build of ${version}: run npm run build:store first.`);
}
if (!existsSync(WEB_EXT)) stop('web-ext is not installed: run npm ci --prefix signing first.');

mkdirSync(SIGNED_FOLDER, { recursive: true });
execFileSync(
  process.execPath,
  [
    WEB_EXT,
    'sign',
    '--channel',
    'unlisted',
    '--source-dir',
    FIREFOX_FOLDER,
    '--artifacts-dir',
    SIGNED_FOLDER,
    '--upload-source-code',
    sourceZip,
    '--approval-timeout',
    APPROVAL_TIMEOUT_MS,
    '--no-input',
    '--no-config-discovery',
  ],
  {
    cwd: PROJECT_ROOT,
    stdio: 'inherit',
    env: childEnvironment(issuer, secret),
  },
);

const signed = readdirSync(SIGNED_FOLDER).filter((name) => name.endsWith(SIGNED_EXTENSION));
if (signed.length === 0) stop('web-ext ended without a signed .xpi in store/signed/.');
for (const name of signed) console.info(`signed: ${join(SIGNED_FOLDER, name)}`);
