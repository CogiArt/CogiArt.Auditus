# Auditus Kanal-Tresor (browser extension)

A Manifest V3 extension for Chromium-based browsers (Chrome, Edge, Opera; Chromium 121 or newer, Opera 107 or newer) and Firefox (153 or
newer, the ESR of July 2026) that keeps the web logins of the services whose messages Auditus
shows (the service keys in `src/shared/vault-service-keys.ts`) in a vault that Auditus stores but cannot read. It fills a login form
once, on the owner's click, and never submits it. The owner guide (German) is `docs/channel-vault.md` in the repository root; the
routes it talks to are in `docs/api.md` ("Browser extension (channel vault)").

The extension has no runtime dependencies: no bundler output, no npm package at run time. TypeScript is compiled with `tsc` alone.
Dev dependencies are pinned to exact versions with a lockfile. Licence: AGPL-3.0-only.

## Build and load

```
cd CogiArt.Auditus.Extension
npm ci
npm run typecheck
npm test
npm run build
```

`npm run build` writes `dist/` (compiled modules plus `static/`: manifest, translations, pages and the icons in `static/icons`, drawn
from the Auditus logo). In Chrome open `chrome://extensions` (Edge: `edge://extensions`), switch on the developer mode, choose "Load
unpacked" ("Entpackte Erweiterung laden") and pick the folder `dist`. There is no store listing yet (store packages: see below); owners
get the store packages from Auditus (Settings, "Kanal-Tresor", download icon: the Chromium package in Chrome, Edge or Opera, the Firefox
package in Firefox, the other one by a small link), which `deploy/build-release.sh` and `deploy/windows/build-windows-bundle.ps1` copy
into every release as `vault-extension/auditus-channel-vault-chromium.zip` and `-firefox.zip`. Node.js
`^22.22.3 || ^24.14.0` (a minimum: 24.14.0 lets the Mozilla review build, which uses Node 24.14.0, build it; CI and releases use the
current 24.x). Opera: `opera://extensions`, the same steps. Firefox: `about:debugging`, "This Firefox", "Load Temporary
Add-on", pick `dist/manifest.json`; an unsigned add-on lives only until Firefox closes (a lasting install needs a Mozilla-signed XPI:
`npm run sign:firefox`, see below). The German manual test guide is `docs/manual-test-firefox-opera.md`.

### Store packages (`npm run build:store`)

`npm run build:store` (`scripts/build-store.mjs`) compiles `src/` into a staging folder, adds `static/` and writes into `store/`
(ignored by git) one unpacked folder and one ZIP per target, named with the version of `package.json` (the build stops when
`static/manifest.json` has another version):

- `auditus-channel-vault-<version>-chromium.zip` for the Chrome Web Store, Edge Add-ons and Opera addons: `background` has only
  `service_worker` (and `type`), no `browser_specific_settings`.
- `auditus-channel-vault-<version>-firefox.zip` for addons.mozilla.org: `background` has only `scripts` (and `type`), no
  `minimum_chrome_version`; `browser_specific_settings.gecko` (id, `strict_min_version`, `data_collection_permissions`) as in the
  shared manifest. Mozilla requires `data_collection_permissions` for every extension created since 2025-11-03
  (https://extensionworkshop.com/documentation/develop/firefox-builtin-data-consent/).
- `auditus-channel-vault-<version>-firefox-source.zip`: the sources AMO asks for because the JavaScript is generated from TypeScript
  (https://extensionworkshop.com/documentation/publish/source-code-submission/): the tracked files of this folder without
  `signing/`, the repository `LICENSE`, `SOURCE-FILES.txt` and an `AMO-SOURCE-README.md` with the Node.js and npm versions of the
  build and the two commands (`npm ci`, `npm run build:store`) that rebuild the Firefox package.

The manifest transformation lives in `scripts/store-targets.mjs`, the ZIP writer in `scripts/zip-writer.mjs` (no dependency). The
ZIPs are deterministic: sorted entries, a fixed timestamp, LF line endings for every text file, no source maps; two builds from the same
checkout with the same Node.js give the same bytes (checked on Windows, also for a rebuild from the source ZIP); identical ZIP bytes
between Windows and Linux are not verified. `test/guards/store-build.spec.ts` builds twice into temporary folders and checks the background key
per target, identical permissions, hosts, shortcut (Ctrl+Shift+F, macOS MacCtrl+Shift+F) and CSP, the version, the absence of test
files, `.map`, `.ts`, build files and `node_modules`, the 132-character store description in every language, and the source ZIP.
The dev build (`npm run build`, `dist/`) keeps the shared manifest for local work; since 2026-12-16 Auditus hands out the two store
packages instead.

`signing/` pins `web-ext` with its own lockfile, so the extension build never installs it. `npm ci --prefix signing`, then
`node signing/node_modules/web-ext/bin/web-ext.js lint --source-dir store/firefox` checks the Firefox package without credentials
(CI does this with `--warnings-as-errors`). `npm run sign:firefox` (`scripts/sign-firefox-unlisted.mjs`) has AMO sign it unlisted
(`web-ext sign --channel=unlisted`, source ZIP uploaded with it) into `store/signed/`; it reads `AMO_JWT_ISSUER` and `AMO_JWT_SECRET`
from the environment only, passes them to web-ext as environment, and stops with exit code 2 and a clear message when one is missing.
The manual workflow `.github/workflows/extension-amo-sign.yml` does the same, only on `main` and inside the GitHub environment
`auditus-amo-signing` (owner approval, environment secrets of these names), and uploads the `.xpi` as an artifact kept 7 days.
The build reads only files git tracks (a rebuild from the source ZIP: the relative paths in `SOURCE-FILES.txt`), refuses symbolic
links and untracked files in `static/`, and empties its output folder only when it is not the extension folder or a parent and
either empty or marked `.auditus-store-build` by an earlier store build. How the owner creates the credentials: `docs/channel-vault.md`, "Firefox dauerhaft".

### One build for every browser (dev build)

There is one `dist/` and one manifest. The differences live in the manifest and in a few run-time checks:

- `background` names the same module file twice: `service_worker` (Chromium; Chrome 121+ ignores `scripts` in MV3, Chrome 120 refused
  it, hence `minimum_chrome_version` 121) and `scripts` (Firefox has no extension service worker and starts an event page from it;
  `web-ext lint` warns `BACKGROUND_SERVICE_WORKER_IGNORED`, which is expected).
- `browser_specific_settings.gecko`: a fixed add-on id `auditus-channel-vault@klacks-software.ch` (under the owner's domain; it never changes once on AMO), `strict_min_version` 153.0 (the first Firefox
  with `documentId` in `webNavigation`, `scripting.executeScript` and `MessageSender`; the fill stays pinned to the document, there is no
  weaker fallback) and `data_collection_permissions` `authenticationInfo` (the encrypted logins go to the owner's Auditus).
- The extension's own pages are recognised by the origin of `runtime.getURL('')`, never by `chrome-extension://` plus the id: in
  Firefox the id is the add-on id, while the pages run on `moz-extension://<UUID>`, a UUID that Firefox draws per install.
- Pairing data differs (owner decision 2026-12-15). Chromium proposes a label from the brands of `navigator.userAgentData` and
  `runtime.getPlatformInfo()` and sends browser, operating system and architecture. Firefox (recognised by its own
  `runtime.getBrowserInfo`, which is never called, and by the missing `navigator.userAgentData`; the platform is shared only when
  both signs say Chromium) proposes nothing and puts neither browser nor platform into the request: the owner names the
  device, and that label goes as `deviceName` and `label`, `os` and `arch` are null. So the only data declared to Mozilla is
  `authenticationInfo` (pairing code, device token, encrypted logins, the owner's device name), no `technicalAndInteraction`. The
  browser's own `User-Agent` header still reaches the server with every request; Auditus does not store it for a device.
- Known Firefox gaps, accepted: `storage.local.setAccessLevel` does not exist (the call fails and is swallowed), so the pairing with
  the device token stays readable for the extension's own content script; `idle` never reports `locked`, so the vault locks on idle
  time and the 15-minute alarm, not at the moment the screen locks.
- The server binds a device to the `Origin` of its pairing request: `chrome-extension://` plus 32 letters `a` to `p`, or
  `moz-extension://` plus a lowercase UUID (`ExtensionOriginRule`, database check `ck_vault_device_origin`).

The manage page (options page) shows a state card with the one next step (not connected, no vault password yet, locked, unlocked),
a collapsed help per section, the password change under its own disclosure, the list of logins with an add form that opens on demand,
and in-page questions before disconnecting or deleting. "Fill this tab" answers which case stopped it (`no-entry`, `wrong-address`,
`no-form`, `refused` for a form that sends elsewhere, `not-allowed` for an injection the browser refused) and writes the reason to the
service worker console (`src/background/fill-log.ts`): outcome, page origin, the browser's error text and, when no login matched, the
number of entries and their login origins; never a user name, password or key.
CI (`.github/workflows/extension-ci.yml`) runs `npm ci`, `typecheck`, `test`, `build` and the guard specs over the built folder.

## Architecture in ten lines

1. **Crypto format v1 (WebCrypto only).** The vault password derives a key-encryption key with PBKDF2-SHA256 (default 1,000,000
   iterations, allowed range 600,000 to 10,000,000, salt 16 bytes, checked by `assertKdfAllowed` before every derivation). That key
   wraps a random 256-bit vault key with AES-256-GCM (12-byte nonce, 48-byte wrapped key). Each entry is AES-256-GCM under the vault key
   with a fresh nonce; its plaintext is UTF-8 JSON with exactly `v`, `loginUrl`, `username`, `password`, `siteOrigins`. No fallback, no
   other format.
2. **Both AAD strings (`src/crypto/aad.ts`).** Wrap: `auditus-vault/v1|wrap|<vaultId>|<algorithm>|<iterations>|<salt in Base64>`.
   Entry: `auditus-vault/v1|entry|<vaultId>|<entryId>|<version>|<serviceKey>`. A server that swaps, relabels or downgrades breaks the
   decryption.
3. **Storage.** `chrome.storage.local` holds the pairing (`pairing`: Auditus origin, device id, device token, a refused flag) and the
   unlock back-off (`unlockBackoff`); it is closed to content scripts at every service worker start (`TRUSTED_CONTEXTS`).
   `chrome.storage.session` (memory only, never given to content scripts) holds the unlocked key (`unlocked`), its end of validity
   (`unlockedUntil`) and a pending fill (`pendingFill`, never a secret).
4. **Lock.** `LockController`: auto-lock after 15 minutes without use (one alarm plus a stored end of validity checked on every read),
   on computer lock or idle, and by hand. Locking clears the session storage.
5. **Pairing.** The owner creates a one-time code in Auditus; the options page sends it with the owner's label of this browser
   (proposed as browser, operating system and architecture, for example "Edge · Windows · arm64", because a browser cannot read the
   name of its computer), the browser name from `navigator.userAgentData` and the platform from `chrome.runtime.getPlatformInfo()` to
   `POST /api/vault/device/pair` and keeps the returned device token. Every later request carries `Authorization: Bearer
   auditus_vault_...` and `X-Auditus-Request: 1`, no cookies, no redirects, and ends after 15 seconds. Every request, the pairing
   included, carries `X-Auditus-Extension-Version` with the manifest version; a server that needs a newer extension answers 426
   `ExtensionTooOld`: the pairing stays, the vault locks, the state is "too-old" ("Die Erweiterung ist zu alt für diesen
   Auditus-Server", with the next step to download it again in Auditus) and nothing is read, stored or filled. A local Auditus forwards
   `http://localhost` to its own address (308, by default `http://127.0.0.1:5080`), so pair with that address: a pairing with
   `http://localhost` fails as a network error and must be made again.
6. **Message routing (`sender-classifier.ts`, `router.ts`).** The sender decides, never a field of the message: the extension's own
   pages may send page commands; the paired Auditus page (top frame, exact origin with port) may propose exactly one thing,
   `open-entry` with a service key and a link; every other sender is ignored. Only the extension's own pages can read the password
   of one login (`entry-password`, by entry id): the edit form shows it masked, an eye icon reveals it, and changing the login address
   or the sites takes it out of the field again.
7. **Trigger 1: "Fill this tab".** The toolbar popup or Ctrl+Shift+F (macOS: Control+Shift+F) injects once into the top frame of the active tab, only when an
   entry has exactly that tab's origin.
8. **Trigger 2: the Open link in Auditus.** `src/content/auditus-page.ts` runs only in the paired Auditus page, on a trusted primary
   click on a link with `data-auditus-vault-service`; it holds the click back and asks the service worker. The worker opens the link
   itself only when the vault is unlocked, an entry for that service decrypts, the link's exact origin is one of the entry's
   `siteOrigins`, and the host permission exists, within 1.5 seconds; otherwise the page replays the click and the link opens as usual.
9. **Fill state machine (`pending-fill.ts`, `fill-coordinator.ts`).** A pending fill belongs to the opened tab and lasts 60 seconds.
   Navigations of other tabs and subframes are ignored; a top-frame navigation outside the entry's site origins drops it. On a ready
   top document on the exact login origin (first fill: exact path of the stored login address) a dry run without a secret looks for a
   login form; only then is the entry decrypted and injected, pinned to that `documentId`, after lock and deadline were checked again.
   The pending fill is removed before the injection and returns only for the password step of a two-step login.
10. **In the page (`fill-in-page.ts`).** Self-contained function: re-checks top frame and origin, refuses a form whose `action` or
    `formaction` leaves the origin, sets the values with the native setter, fires `input` and `change`, never submits or clicks.

## Security rules the guard specs enforce (`test/guards/`)

- Every `.ts` file under `src` and the scripts start with the copyright header; one type per file.
- Forbidden in the sources: dynamic code evaluation, `allFrames`, form submission (`.submit()`, `.requestSubmit()`), `.click()` (except
  the one replayed click of the Auditus page script), HTML string insertion (`innerHTML`, `outerHTML`, `insertAdjacentHTML`) and the
  document-level stream write, `localStorage`, `sessionStorage`, the page's main world for injected code, the external-message
  listeners, `console.log`, widening the storage access level to untrusted contexts, and any `setAccessLevel` call other than the one
  that closes local storage.
- The manifest: Manifest V3, Chromium 121 or newer and Firefox 153 or newer (fixed gecko id), exactly the planned permissions, no host permission up front (only optional hosts,
  requested per exact host after a click), the CSP `script-src 'self'; object-src 'none'; base-uri 'none'`.
- Every translation key the manifest, the code and the pages name exists in all four languages; every service key has a label; login
  suggestions exist only for known services and are HTTPS addresses.

Other rules kept by design and tested in `test/`: never fill on page load, in a subframe or after a redirect to another origin; never
send a password to a page; the server only ever receives ciphertext, nonces, key-derivation parameters and service keys.
