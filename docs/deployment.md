# Running Auditus on a server (native installation)

Delivery L5 of the login design (`docs/superpowers/specs/2026-12-02-cogiart-auditus-internet-login-design.md` in the Klacks super
repository). Owner decision 2026-12-05: **native installation, no Docker.** Auditus, Klacks.Stt, PostgreSQL and Caddy run as systemd
services on one Ubuntu 26.04 server; the server never builds anything (no SDK, no Node, no Go there). Until gate L7 Caddy lets
**only the owner's address** through; everyone else gets 403 (404 on `/mcp`, which only this server itself can reach, see "MCP for
programs on the same server").

## Layout

| What | Where | Owner, mode |
|---|---|---|
| Releases (API with UI in `wwwroot`, WhatsApp helper, Klacks.Stt) | `/opt/auditus/releases/auditus-<date>-<time>-<commit>` | root, read-only for the services |
| Active release | `/opt/auditus/current` (symlink, switched in one rename) | root |
| API data: key ring, `setup-code.txt`, helper stores | `/var/lib/auditus` (`keyring/`, `helpers/`) | `auditus`, 0700 |
| Speech models | `/var/lib/auditus-stt/models` | `auditus-stt`, 0700 |
| Settings and secrets | `/etc/auditus/auditus.env` (root:auditus 0640), `/etc/auditus/stt.env` (root:auditus-stt 0640) | root |
| Key ring certificate | `/etc/auditus/keyring-certificate.pfx` (root:auditus 0640), password in `auditus.env` | root |
| Backups | `/srv/auditus/backups/auditus-<kind>-<time>.dump.age` and `.keyring.tar.age` | root, group `auditus-fetch` read-only (0750/0640) |
| Backup fetch (SSH, read-only) | user `auditus-fetch`, `/var/lib/auditus-fetch/.ssh/authorized_keys` (root-owned), forced command `/usr/local/sbin/auditus-fetch-serve` | root |
| Backup public key | `/etc/auditus/backup-recipient.txt` | root |
| Caddy | `/etc/caddy/Caddyfile`, allowlist `/etc/caddy/auditus-allowlist.caddy`, admin socket `/var/lib/caddy/admin.sock` (caddy, 0600) | root |

Services: `auditus-api` (user `auditus`, the unix socket `/run/auditus/api.sock` only and no TCP port; the primary group of the
service is `auditus-proxy` (`auditus` stays a supplementary group), whose only other member is `caddy`, so `/run/auditus` (`0750`) and
the socket belong to it, and Auditus gives the socket `0660` once it listens: only Caddy, Auditus and root can open it; `ProtectSystem=strict`, `ProtectHome`, `NoNewPrivileges`,
`PrivateTmp`, `SystemCallFilter=@system-service`, `ProtectProc=invisible`, writes only `/var/lib/auditus`, `MemoryMax=2G`),
`auditus-stt` (user `auditus-stt`, `127.0.0.1:5095` only, with its key, 4 threads, the same sandbox, `MemoryMax=3G`),
`postgresql@19-main` (unix socket only: `listen_addresses = ''`, no TCP port at all; Auditus connects over the socket with peer
authentication, there is no database password; every run of `server-setup.sh` revokes `CONNECT` on the database `auditus` from `PUBLIC`; the way back is `runuser -u postgres -- psql -c "GRANT CONNECT ON DATABASE auditus TO PUBLIC"`, which holds only until the next run, so grant another role by its own name to keep it; a database dropped and created again by hand is open again until `server-setup.sh` runs or you run the `REVOKE CONNECT ON DATABASE auditus FROM PUBLIC` again), `caddy` (80/443 TCP, the only public ports; HTTP/3 is off and UDP 443 is closed in
UFW; its admin API is a unix socket only the caddy user can open, so no other process on the server can change the proxy),
`auditus-backup.timer` (nightly). Docker is installed on the server but stopped and disabled; it is not used.

Auditus runs in the internet mode: `Auditus__Deployment__Mode=Internet`, `PublicOrigin=https://<host>`,
no `TrustedProxyNetwork` (Caddy on the same server reaches the API over the unix socket, which is the trusted proxy; `Urls` is set
in the unit; see `docs/api.md`, "Deployment mode"; loopback is no longer trusted), `Security__KeyRingPath=/var/lib/auditus/keyring` with the certificate. The WhatsApp helper is a
child process of the API and runs in its sandbox; its path and SHA-256 come from the release (`release.env`).

## First installation

**SSH keys on Windows:** every private key this guide creates or uses (the server key `-ServerKey`, the runner key, the backup
fetch key) must be readable by your own Windows user only, otherwise the Windows OpenSSH refuses it with
"UNPROTECTED PRIVATE KEY FILE" and the connection fails. Right after creating or copying a key, run once:

```
icacls <key> /inheritance:r /grant:r "%USERNAME%:R"      # cmd
icacls <key> /inheritance:r /grant:r "$($env:USERNAME):R"  # PowerShell
```

(`deploy.ps1` and `fetch-backup.ps1` prefer the OpenSSH of Git for Windows, which does not check the ACL; a plain `ssh` or `scp`
of Windows does, and so do both scripts on a PC without Git for Windows.)

1. DNS: A and AAAA of the host name point to the server. UFW allows 22/tcp, 80/tcp and 443/tcp (no 443/udp: HTTP/3 is off).
2. Copy the `deploy` folder to the server and run, as root:
   `bash deploy/server-setup.sh auditus.example.org 19 Europe/Zurich`
   The third argument is the installation's time zone (default `Europe/Zurich`); it is written as `Auditus__TimeZoneId` into
   `/etc/auditus/auditus.env`, because the server itself runs on UTC and Auditus otherwise takes UTC for "today", the day part of
   the start greeting and the quiet hours. A auditus.env without the line gets it on the next run; one that has it keeps it (change
   it there by hand, then `systemctl restart auditus-api`). **Servers prepared before 2026-12-13** have no such line: run the script
   once more (or add the line by hand) and restart the API. From then on the day of the installation, the quiet hours of the
   owner notifications and the day of the token budget follow that zone instead of UTC.
   It adds the PGDG and Caddy package sources (unattended-upgrades covers them too), installs PostgreSQL 19, Caddy,
   `aspnetcore-runtime-10.0` and `age`, creates users, folders, the database, the settings with a generated speech key, the key ring
   certificate and the backup key pair, installs the units and the Caddyfile with an **empty** allowlist, and disables Docker. It never
   overwrites an existing secret.
3. Store in the password manager: `/root/auditus-backup-identity.txt` (the private backup key); **only after it is stored**, delete it
   on the server with `shred -u /root/auditus-backup-identity.txt` (until then the server can open its own backups). Store
   also a copy of `/etc/auditus/keyring-certificate.pfx` and the line `Security__KeyRingCertificatePassword` of
   `/etc/auditus/auditus.env` (never in the same place as the backups).
4. Deploy a release from the development PC (next section). While no account exists, its last lines show the **setup link**
   (`https://<host>/setup#code=XXXX-XXXX-XXXX-XXXX`); keep it for step 6. **Agents and automation** deploy with
   `deploy.ps1 -HideSetupLink`: their output is logged, so the install then only names `sudo auditus-setup-link`.
   Authorise the backup fetch key of the owner's PC (made there once with
   `ssh-keygen -t ed25519 -N "" -C auditus-fetch -f C:\SourceCode\Hetzner\auditus_fetch_ed25519`, then the key protection at the top of this section):
   copy only the `.pub` file to the server and write, as root,
   `printf 'restrict,command="/usr/local/sbin/auditus-fetch-serve" %s\n' "$(cat fetch.pub)" > /var/lib/auditus-fetch/.ssh/authorized_keys`.
5. Speech models: **the owner loads them** (owner decision 2026-12-25: no model is downloaded without an explicit yes; before that,
   from 2026-12-09, Auditus downloaded them by itself). After a fresh installation sign in, open the settings, section "Speech": the
   card names the missing models (the chosen recognition model, Parakeet by default, and Supertonic) with size, source and licence.
   The button there has Klacks.Stt download them, with Auditus' own key, which stays on the server. The download takes a few
   minutes; meanwhile the UI says "Sprachmodelle werden geladen …". A failed download is not repeated by itself: click again.
   `journalctl -u auditus-api` shows one line per installation call, "Speech model install: <model> <ms> ms, outcome Installed"
   (`outcome NotAllowed` means Klacks.Stt refused the key, `Unreachable` that it was not reachable). A server that already has the
   models changes nothing: they are not reported missing and nothing is downloaded, also with an older Parakeet.
   After updating Klacks.Stt by hand restart `auditus-api` too (the deploy does it): a model it then misses is named on the settings page.
   Running Auditus with speech means using the models under their licences: Parakeet TDT 0.6B v3 (NVIDIA, CC-BY-4.0), Ribbon 1 (OpenWhispr, AGPL-3.0; only when chosen) and
   Supertonic 3 (Supertone, BigScience OpenRAIL-M, with use-based restrictions); the UI lists them on the page of third-party
   licences. Fallback by hand (for example to install before the first start of the API):
   ```
   key=$(sed -n 's/^Stt__ApiKey=//p' /etc/auditus/stt.env)
   curl -fsS -X POST -H "Authorization: Bearer $key" http://127.0.0.1:5095/v1/models/parakeet-tdt-0.6b-v3-int8
   curl -fsS -X POST -H "Authorization: Bearer $key" http://127.0.0.1:5095/v1/models/supertonic-3-int8
   unset key
   ```
6. First setup: open the setup link from step 4 from an allowed address. The page takes the one-time setup code from the link
   (the part after `#` never reaches the server, so it is in no Caddy or API log), removes it from the address bar and asks only for
   the password, then for one second way, a passkey (recommended; Windows or the browser opens its own window, on a PC without a
   fingerprint reader the phone works by QR code) or the authenticator app, and shows the recovery codes. The other way can be
   added later in "Profil". A browser without passkey support is offered only the app. Lost the link? `sudo auditus-setup-link` on the server shows it again (it
   reads `PublicOrigin` and `SetupCodePath` from `/etc/auditus/auditus.env`, default **`/var/lib/auditus/setup-code.txt`**, 0600, user
   `auditus`, and first asks the API over its socket whether the setup is still open, so it never shows a dead link). Opening the link
   checks the code silently (`POST /api/session/setup/code`) and goes straight on to the password; the code window appears only when
   the link brought no code or a wrong one, and then tells the user to open the setup link again (the server command is only a small
   hint for administrators). The code is never written to the journal; the
   journal only says that the setup is open and names `auditus-setup-link`. Without the code file the command says whether Auditus is
   set up already, not running (`systemctl status auditus-api`), or needs a restart (after `auditus-reset-owner`).
   **Servers prepared before 2026-12-06:** run `bash deploy/server-setup.sh <host>` once more (it never overwrites a secret); it
   installs `auditus-setup-link` and the `auditus-install-release` that calls it.
   **Warning:** `server-setup.sh` stops and disables Docker and containerd, renews units and packages and
   overwrites the whole Caddyfile: back the Caddyfile up first and enter your own changes again afterwards.
   A restart of Auditus before the setup (a reboot, another deploy) **keeps** the code: the start reuses the code still in the file
   (and sets the file back to 0600), so the link from the installation stays valid until the setup is done, for at most **7 days**
   (`SetupCodeRules.MaxAgeDays`). The age counts from the file's last write time, which Auditus sets when it writes a new code and
   never touches for a kept one, so a restart keeps the age too. An older code is replaced at the next start, the next setup step and
   the next read of the session state; `sudo auditus-setup-link` asks that state first, so it always shows the current link (after
   7 days a new one: open the link it shows, not the old one). A missing or damaged file also makes a new code, and
   `auditus-reset-owner --confirm` deletes the file, so the next start after a reset makes a new one with a new age. The count of
   wrong codes lives in memory: a restart lifts a running block, the code stays.

## Deploying a release (update)

**Order for a server that is set up already.** A delivery does not renew the scripts in `/usr/local`. Before the first delivery with
`run-command.sh`, copy the files below from `deploy/` to the server (for example to `/root/`) and run there, in this order:

1. `install -D -m 0755 /root/run-command.sh /usr/local/lib/auditus/run-command.sh`. **Always first:** without it the new
   `auditus-install-release` refuses every install and the new `auditus-reset-owner` every call, before they change anything.
2. `install -m 0755 /root/install-release.sh /usr/local/sbin/auditus-install-release`
3. `install -m 0755 /root/auditus-reset-owner /usr/local/sbin/auditus-reset-owner`
4. `install -m 0755 /root/backup.sh /usr/local/sbin/auditus-backup`
5. `install -m 0755 /root/auditus-restore /usr/local/sbin/auditus-restore`; on a server without `auditus-restore` follow "Delivering the
   restore command to a running server", because it also needs its unit.
6. `install -m 0755 /root/auditus-owner /usr/local/sbin/auditus-owner` and
   `install -m 0755 /root/auditus-house-hosts /usr/local/sbin/auditus-house-hosts`.
7. Only then deliver the release, as follows.

From the development PC (PowerShell 7), in the Auditus repository:

```
pwsh deploy/deploy.ps1                 # builds HEAD
pwsh deploy/deploy.ps1 -Ref origin/main
pwsh deploy/deploy.ps1 -SkipInstall    # only build and fetch the archive
pwsh deploy/deploy.ps1 -HideSetupLink  # agents/automation: never print the setup link
```

The script bundles the commit (`git bundle`, also for local branches), takes `deploy/build-release.sh` from that commit, builds on the Hostinger runner under
`/srv/klacks-ci/heavy.lock` in `/srv/klacks-ci/work/auditus-release` (`deploy/build-release.sh`: UI production build, `dotnet publish`
linux-x64 framework-dependent, the WhatsApp helper with the Go toolchain pinned in `CogiArt.Auditus.Helpers/go.mod` and its official
SHA-256, Klacks.Stt at the tag in `deploy/stt-version`, and the channel vault's browser extension from its store build as
`api/vault-extension/auditus-channel-vault-chromium.zip` and `-firefox.zip`, both SHA-256 in `RELEASE`), copies the archive to this PC (`%USERPROFILE%\CogiArt.Auditus.Releases`, the
last 3 are kept) and from there to the server. The runner never gets the server's key. The runner is still a trust boundary: the checksum and the commit line in `RELEASE` come from it too, so they catch
mistakes, not a compromised runner (whoever controls the runner can ship code that runs on the server). On the server `auditus-install-release`
checks the SHA-256, **writes an encrypted dump first**, unpacks into a new release folder, writes `release.env`, switches `current`,
restarts `auditus-stt` and `auditus-api` and checks both (Stt on 127.0.0.1, the API as the user `caddy` with `curl --unix-socket
/run/auditus/api.sock` and the public `Host` header, otherwise the host filter answers 400). A failed check switches back to the previous release; on a first installation there is none, so the new one stays and the script says so. The three newest releases stay.

**One server script at a time.** `auditus-install-release`, `auditus-restore`, `auditus-backup` and
`auditus-reset-owner --confirm` take the lock `/run/kc/auditus.lock` before their first change. While one of them runs, another one
refuses at once and changes nothing, also the nightly backup, which then fails and writes nothing. After the lock
`auditus-install-release` and `auditus-restore` first stop commands an interrupted script left behind. A script that calls another one
passes the lock on (the backup before a deployment or a restore). The lock ends with the process; the file stays and is never
removed. All four are copies in `/usr/local/sbin`, which a delivery does not renew: renew them in the order at the top of this section.
`auditus-owner --move-begin`, `--move-commit` and `--move-abort` take no lock: the script that moves the sign-in calls them and holds
it. Call them by hand only when no installation or restore is running, because both stop them. While the move runs,
`auditus-install-release` and `auditus-restore` refuse. After it, a switch to a release without `owner-handover` is allowed with a warning.

**A stopped command is a failure.** systemd counts a command ended by a signal as finished. `auditus-install-release` and
`auditus-reset-owner` therefore run the program behind `/usr/local/lib/auditus/run-command.sh`, in a unit of `Type=oneshot`.

**Key ring check before the switch.** A release whose `RELEASE` holds a line `keyring-check` is asked first, with the service's user
and environment (`systemd-run`, `--check-key-ring`; read-only file system, private `/tmp`, no new privileges, at most 60 seconds),
whether it can use the key ring. It answers only `yes`, `empty` or `no`, writes
no key and prints no key material. A ring in which every key has expired is `yes` when the certificate opens it: the next start writes a new
key. `empty` means that the key ring folder is missing or holds no key; it is accepted only for the first
installation (`/opt/auditus/current` does not exist, not even as a link). Otherwise, on anything but `yes` nothing is switched, the unpacked folder is removed and
the running version stays. The check covers the key ring only; the rest of the start check of the server mode shows in the health check after the switch, which switches
back on failure. A check without an answer (time limit, `systemd-run` or the program failed) is reported as such and switches nothing
either.

**`auditus-install-release --rollback` does not ask the key ring:** it switches to the other release without this check.

**Open points of the key ring check:**

- The script installed on the server, `/usr/local/sbin/auditus-install-release`, must be replaced before the first delivery of a release
  with the check, otherwise nothing is asked: follow the order at the top of this section (`run-command.sh` first). Compared with commit `ae96630a` it is,
  with `run-command.sh` and `auditus-reset-owner`, what is put on the server by hand from `deploy/`: `deploy.ps1` takes `build-release.sh` to the build runner itself, and
  `deploy/tests/` never goes to the server.
- The Docker company server (`company-server/`) has no key ring check before it switches.
- A first installation that failed its health check stays installed. When the start check of the server mode refused its start, it never
  wrote a key, however often the unit restarted it, so every further delivery answers `empty` and is refused until one of two things is
  done: fix the cause and restart the services, so the installed release starts and writes its first key, or remove
  `/opt/auditus/current`.

Rollback by hand: `auditus-install-release --rollback` (the newest other release). While `/etc/auditus/sign-in-at-house` exists,
`auditus-install-release` switches (install and rollback) only to a release whose `deploy/app.conf` lists `owner-mark`; do not delete
the file. A release from before the unix socket (2026-12-05) does not start with the later settings, and a later one not with the earlier: switching across that change
needs the unit `/etc/systemd/system/auditus-api.service`, `/etc/auditus/auditus.env` (with `TrustedProxyNetwork=127.0.0.1/32`, which only a release from before the unix socket needs; every
current release refuses to start with it), the
Caddyfile and `/usr/local/sbin/auditus-install-release` of the same time restored first (`systemctl daemon-reload`, `systemctl restart
caddy`), then `--rollback`. A database migration is not rolled back; restore
the pre-deploy dump for that (see "Restore").

**Going back deletes older messages of the assistant again.** A release from before the shared setting for how long conversations are
kept deletes with its fixed time of 5 days (older ones: 30 days) at its start: every message older than that is gone, also one the
longer time had kept. Take a backup first (`auditus-backup`, see "Backups and restore").

**Derived sessions** (opened by a sign-in at another app or with an emergency link) mean nothing to a release that does not know them; it would take them for
ordinary ones. A release that knows them has the line `derived-sessions 1` in `RELEASE`. Before
`auditus-install-release` switches from such a release to one without the line (`--rollback`, the switch back after a failed check, an
older archive), it stops `auditus-api` and ends them in the database. When the database refuses, nothing is switched and `auditus-api`
stays stopped: repair the database and run the command again. The script on the server must be renewed (see "One server script at a
time") before the first delivery of a release with the line. A switch by hand, without the script, ends nothing.

**Access of other apps** (a token issued for another app, a connection paired by root on this server) is limited to that app and to this
server only by a release with the line `app-access 1` in `RELEASE`. While such a token, connection or pairing code is valid, or when the
database does not answer, `auditus-install-release` does not switch to a release without the line; after a failed check the new release
then stays installed. To go back, first revoke the access tokens issued for other apps in Auditus and end the paired apps at a terminal
with `auditus-owner --disconnect-all-apps`, then run the command again. The script on the server must be renewed before anything pairs that way.

**A model taken over from another app** is known only to a release with the line `shared-ai 1` in `RELEASE`. While such a choice is
stored, or when the database does not answer, `auditus-install-release` does not switch to a release without the line, because that
release would answer with the own providers instead; after a failed check the new release then stays installed. To go back, first
choose the own providers again in Auditus (AI settings), or, when the page cannot be reached, run `auditus-owner --forget-shared-ai
--confirm` at a terminal; Auditus then uses its own providers. Then run the command again. The renewed `install-release.sh` (and
`auditus-owner`) must be on the server before the first model is taken over.

**Rule for migrations:** a migration may only add (new tables; new columns that are nullable or have a database default) as long as
the previous release can still be switched back to. Part of the start checks runs only after the migration, and after a switch back
the previous release has to keep running on the new database.

## Supply chain of a release

- Klacks.Stt: the tag `v<deploy/stt-version>` must be exactly the commit in `deploy/stt-commit`; a moved tag stops the build.
- CogiArt.Common (the shared settings library of Dictor and Auditus, git submodule `common/CogiArt.Common`, compiled into UI and API
  from its sources): the gitlink of the built commit is the pin (no pin file). A git bundle carries no submodule, so `deploy.ps1`
  makes a second bundle `cogiart-common.bundle` of the gitlink commit from the local submodule (it stops when the submodule is not
  initialised or lacks that commit: `git submodule update --init`) and sends it along; `build-release.sh` clones it into the source
  tree, checks out exactly the gitlink commit (no bundle or another commit stops the build; the runner never fetches the library),
  checks that the API publish carries `CogiArt.Common.Api.dll` and writes `common <commit>` into `RELEASE`; `deploy.ps1` checks that
  line against the gitlink. A commit from before the submodule (2026-12-17) builds without it. Every Auditus clone and worktree needs
  the submodule (`git clone --recurse-submodules`, or `git submodule update --init` after a pull that adds or moves the pin); without
  it the API build stops with a message. The pin and the library's outbound HTTP are recorded in
  [`klacks-divergences.md`](klacks-divergences.md) and guarded by `PinnedCommonGuardTests` and `CommonOutboundHttpGuardTests`.
- UI: `npm ci --ignore-scripts` from the lock file (no install script of a dependency runs on the runner).
- Vault extension: the same, `npm ci --ignore-scripts` in `CogiArt.Auditus.Extension`, then `npm run build:store` into the work folder
  (only files git tracks; deterministic ZIPs); its Chromium and Firefox packages are copied next to the API, outside `wwwroot`, under
  fixed names without the version. The owner downloads them in the settings (`GET /api/vault/extension/chromium` or `/firefox`, owner
  session only). A release from before 2026-12-16 has the single `auditus-vault-extension.zip` instead, so after a rollback to it the
  new routes are gone with the new code; a release from before the first extension download has none and the route answers 404.
- Go: the toolchain pinned in `go.mod` is checked against the SHA-256 that go.dev lists for it at download time; this trusts go.dev
  (TLS), it is not a hash pinned in the repository.
- `deploy.ps1` accepts only a release file name `auditus-<date>-<time>-<commit10>.tar.gz` of the commit it sent, checks the SHA-256
  after the copy and that `RELEASE` in the archive names that commit.
- Signal helper `auditus-sm`: not built by `build-release.sh`. The workflow `sm-build` builds it twice per target and, with
  `release_tag`, puts the identical binaries, `SHA256SUMS` and `THIRD-PARTY-NOTICES.txt` into a release draft.
  `deploy/auditus-sm.pin` names that tag and the SHA-256 of `auditus-sm-linux-amd64` and of the notices. `deploy.ps1` downloads both
  with the owner's `gh` (a draft is enough), checks them against the pin of the commit it builds and sends them to the runner;
  `build-release.sh` checks them again, puts them into `helpers/` (`auditus-sm`, `THIRD-PARTY-NOTICES-auditus-sm.txt`) and
  names tag and hash in `RELEASE`; `auditus-install-release` checks the hash and writes `Helpers__Signal__Path` and
  `Helpers__Signal__Sha256` into `release.env`. Only the check on this PC binds the binary to the pin; the checks on the runner
  and the server catch transfer and packing mistakes. Never delete or replace a release that a pin names: a commit with that pin
  can then no longer be built (the deploy stops). A new helper version: new draft in `sm-build`, then a new pin (see
  `CogiArt.Auditus.Helpers/docs/bump.md`). A commit from before `deploy/auditus-sm.pin` (2026-12-07) builds without the Signal
  helper.
  **Servers whose `auditus-install-release` is older than 2026-12-07** do not write the Signal lines (the helper stays off):
  renew the scripts in the order at the top of "Deploying a release (update)".
  The pin also names `sums-sha256` (the SHA-256 of `SHA256SUMS` of that release); `deploy.ps1` and `build-release.sh` ignore it,
  Auditus uses it for «Hilfsprogramm einspielen». The server sets `Helpers__Signal__Path`, so the command is not offered there; the
  server stays on the pinned helper of its release.
- «Hilfsprogramm einspielen» (own PC or server without `Helpers:Signal:Path`): `POST /api/linked-device-helpers/signal/install`
  downloads the Signal helper for the running OS/architecture from the GitHub release into `<HelperDataPath>/bin/<tag>/` (next to
  it `THIRD-PARTY-NOTICES.txt`). Trust: the pinned tag through `sums-sha256` of the pin compiled into Auditus; every newer tag
  through `manifest.json` + `manifest.json.sig`, signed in CI with the secret `AUDITUS_SM_SIGNING_KEY` of the GitHub environment
  `auditus-sm-signing` (runs of `main` only, each approved by the owner; ECDSA P-256) and checked
  with the public key `deploy/auditus-sm-signing.pub` compiled into Auditus. While that file is empty (before the owner ran
  `scripts/new-sm-signing-key.ps1`), only the pinned tag can be installed. Never older than the installed release or the pin.
  Outgoing: `api.github.com` (release list, at most daily, no credentials), `github.com` and its release download hosts; no proxy (`Helpers:HttpsProxy` is passed only to the helpers: Auditus' download
  refuses private addresses at connect time, which a proxy in the own network would be).
- Mail servers and AI providers in a private network (since 2026-12-11): in the internet mode Auditus connects to a mail server
  (IMAP) and to the stored endpoint of an AI provider on the internet. An address on the server itself or in a private network
  is refused **unless the owner approved it** in the settings, section "Konten", card "Freigegebene private Ziele"
  (`docs/api.md`, "Approved private destinations"). The list is empty after an installation, so a mail server in the office
  network, Proton Mail Bridge or an Ollama on the server work only after their address is approved there: a private address or
  network (10/8, 172.16/12, 192.168/16, 100.64/10, fc00::/7), with a port if wanted; an address of the server itself (127.0.0.1,
  ::1, an own interface address) only as a single address **with** its port, so that an approved Ollama (127.0.0.1, port 11434)
  does not open another service on the server's own addresses. This cap covers loopback and the addresses of the machine or
  container Auditus itself runs in. In a Docker or company-server installation it also covers the container's own network: the
  neighbouring containers (the database, the speech service, the reverse proxy) and the host as gateway are reached only through
  an entry for that single address with its port, never through a network entry. So in a plain Docker installation an Ollama on
  the Docker host is approved as the gateway address with port 11434 (on a company server the host stays unreachable from an
  instance whatever is approved, see the egress rules), and approving the office network does not open the database beside Auditus. Only the
  gateway address of the container network is capped this way: the host's own address in the office network is an ordinary
  address of that network, so an approved office network also reaches host services that listen there. With host
  networking the same holds for every host in the host's private networks. The server's own public address (when it is on a
  network interface of the machine or container Auditus runs in: not when the cloud maps it from outside, and not the host's
  address seen from a container without host networking) is refused too until it is approved with its port: a connection to
  it stays on the server. A mail server on the same machine therefore needs its address approved with port 993. Link-local addresses (169.254/16 with the cloud metadata service,
  fe80::/10) can never be approved. A change needs a fresh sign-in, is written to the sign-in log and reported to the owner's
  notification recipient; it applies at once.
- Outgoing proxy for the AI calls: the AI clients follow `HTTPS_PROXY`, `HTTP_PROXY`, `ALL_PROXY` and `NO_PROXY` of the service's
  environment (`/etc/auditus/auditus.env`; read once at start, so restart the service after a change). The proxy itself may have
  a private address and needs no approval: it is the operator's configuration. What Auditus checks with a proxy: it resolves the
  destination of every AI request itself and refuses a private address that is not approved before anything is sent to the
  proxy. What it cannot check: the proxy resolves the name again and opens the connection itself, so a name that the proxy
  resolves differently than the server (split DNS, a name only the proxy knows) goes where the proxy sends it. Whoever needs
  that last check sets it in the proxy's own rules (no private destinations, or only the approved ones). An approved private
  destination also follows the proxy configuration: unless `NO_PROXY` names it, the request goes to the proxy, and the proxy
  connects from its own place (an approved `127.0.0.1` would then be the proxy's own machine, not this server). List every
  approved private destination that Auditus must reach directly in `NO_PROXY`. The provider discovery follows the proxy too;
  it never reaches a private address, approved or not, and refuses a name the server itself cannot resolve (so on a server
  whose own DNS resolves no public names it finds nothing, and providers are added by hand). Mail (IMAP), the
  Mastodon, Discourse and Misskey clients, the Telegram bot client and the helper download never use a proxy.
- After removing an approval, an AI connection that is already open can still be reused for up to two minutes; a new connection
  is refused at once.
- Channel vault: a pairing code that waits while the service restarts (also by a deploy) stops working; the owner makes a new one
  (the code is stored as a keyed hash whose key lives only in the memory of the running service).

## Allowing the owner's address (until gate L7)

Edit `/etc/caddy/auditus-allowlist.caddy` (format: `deploy/caddy-allowlist.caddy.example`): one `remote_ip` line with the owner's
IPv4 address as `/32` and his IPv6 prefix (`/64` or the prefix of his provider), and the `handle` block. Then:

```
caddy validate --config /etc/caddy/Caddyfile && systemctl reload caddy
```

`systemctl reload caddy` runs `caddy reload` as the caddy user over the admin socket. When the admin address itself changes (as
with the move from `localhost:2019` to the socket), use `systemctl restart caddy` once instead.

An empty file (comments only) means every client gets 403 (only this server itself reaches `/mcp`, see "MCP for programs on the
same server"). Use `remote_ip`, never `client_ip`. **Opening Auditus for everybody**
(removing the allowlist so that every address reaches the `handle` with the upstream) happens only after gate L7 and the owner's
release; not before.

## MCP for programs on the same server

Off by default. With it on, a program **on this server** (for example a sibling app) can read Auditus through `/mcp` with a token;
from every other computer `/mcp` stays 404 (rules: `docs/api.md`, "External AI tools (MCP)").

1. The server needs the current `/etc/caddy/Caddyfile` with the `auditus_mcp` block. A release does **not** update it. Do **not**
   run `deploy/server-setup.sh` for this: it also stops and disables Docker and containerd, renews units and packages and overwrites
   the whole Caddyfile. Change the Caddyfile alone, as root, with `deploy/Caddyfile` of the release copied to `/root/Caddyfile.new`
   (`auditus.example.org` stands for your host name):
   ```
   cp -a /etc/caddy/Caddyfile /root/Caddyfile.before-mcp
   sed -i 's/^AUDITUS_HOST {/auditus.example.org {/' /root/Caddyfile.new
   diff /root/Caddyfile.before-mcp /root/Caddyfile.new    # carry over by hand what you had changed yourself
   caddy validate --config /root/Caddyfile.new --adapter caddyfile
   install -m 0644 /root/Caddyfile.new /etc/caddy/Caddyfile && systemctl reload caddy
   ```
   Back to the old one: `install -m 0644 /root/Caddyfile.before-mcp /etc/caddy/Caddyfile && systemctl reload caddy`.
2. **Tokens made on a PC do not work on a server.** A token of the internet mode starts with `auditus_server_mcp_`, one of the local
   mode with `auditus_mcp_`; a data folder moved from a PC keeps its tokens and its main switch, but every call with such a token is
   refused (401). Nothing has to be revoked before step 3. The token list still shows them as active, under the server's prefix
   (Auditus keeps only a fingerprint and cannot tell them apart), and they count towards the ten: revoke those created before the
   move in the list at step 4.
3. Add `Auditus__Mcp__AllowFromSameMachine=true` to `/etc/auditus/auditus.env`, then `systemctl restart auditus-api`.
4. Sign in to Auditus as usual, "Settings", "External AI tools (MCP)": switch it on and create a token.
5. The program calls `https://<host>/mcp`, and `<host>` must resolve to `127.0.0.1` or `::1` **for that program** (a private hosts
   file of its systemd unit). A call that goes to the server's public address is refused.

What "same server" means: every local user and process can reach `/mcp` (the token is what stops them), and whatever relays outside
traffic to Caddy over loopback (an SSH port forward, a tunnel, another local proxy that forwards to port 443) counts as this server.
A caller that is not admitted gets 404 before any other check.
Off again: remove the line and restart `auditus-api`. The Docker layout (`company-server/`) does not support this.

### Connecting Ratio with one command

`ratio-connect auditus` does steps 3 to 5 for Ratio after one yes of root. Ratio may then use the eleven reading tools; the names and
addresses Auditus recognizes reach it masked (names in the text of a note or in a subject can stay readable), and it cannot get the
unmasked scope. Before it:

1. Do step 1 above and check it by hand, because the command cannot tell which line gave the 404. All three have to hold:
   ```
   grep -n 'auditus_mcp' /etc/caddy/Caddyfile          # the block and its use, as in deploy/Caddyfile of the release
   caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile
   systemctl reload caddy && systemctl is-active caddy
   ```
   In the block the 404 for every address that is not loopback has to stand before the allowlist. The command asks `https://<host>/mcp` from the server's own outward address and stops unless the
   answer is 404. It asks from this server only: check once from another network as well.
2. Install this release, and renew `/usr/local/sbin/auditus-owner` from the `deploy/` folder of the release (`install -m 0755`).
3. Add these two lines to `/etc/auditus/frame.conf`:
   ```
   SAME_SERVER_PATHS=/mcp
   SAME_MACHINE_SWITCH=Auditus__Mcp__AllowFromSameMachine
   ```
   There must be no `/etc/auditus/server.conf`.
4. Install the Ratio release that names Auditus in its `deploy/app.conf`, run Ratio's `setup.sh` again, then `ratio-connect auditus`.

The yes switches "External AI tools (MCP)" on when the owner never touched that switch. An owner who switched it off is not overruled:
the command then ends with a message, and turns `AllowFromSameMachine` off again if it had turned it on. `auditus-owner --app-token status ratio` shows the state without a secret. The owner sees the token
"Ratio" in the settings; revoking it there works at once, and only `ratio-connect auditus --again` connects after that.

After `auditus-restore` Ratio has no access and the switch is off: the owner first switches "External AI tools (MCP)" on in the settings,
then `ratio-connect auditus --again`. After a restore of Ratio alone the second is enough.

Way back: `ratio-connect auditus --answer no` ends the access and keeps the no. The line `Auditus__Mcp__AllowFromSameMachine=true` and the switch
in the settings stay for other programs; remove the line and restart `auditus-api` to close `/mcp` altogether. Do the way back
**before** a rollback to a release without `connections` in `RELEASE_COMMANDS`, which cannot end the access by command.

## Pairing with the app that handles the sign-in

On a server these commands and those of the emergency link are called as `auditus-owner <command>`; the order for handing the sign-in
over is in "Handing the sign-in to another app".

Root's commands of the program (`RELEASE_COMMANDS` names them as `pairing`): `--pair-offer <app> --return-origin <origin>` and
`--withdraw-pairing <id>` on the side that handles the sign-in; `--link-to-house` (the pairing code on standard input),
`--disconnect-all-apps` and `--forget-same-server` (after a copy of the database moved to another server) on the side that hands it
over. They run before the migration and the start: on an older database `--link-to-house` ends with exit code 4. An installation in a
local network is not paired (exit code 9). Call these commands only through `auditus-owner`, never the program directly: the script
holds the lock of the server scripts. Of the scripts, only `auditus-restore` calls one of them, `--forget-same-server` (see the
restore).

## Emergency link

Once the sign-in is handed over, root can create a link that opens Auditus without the other app: the program's `--emergency-link`
(written to a terminal only) or `--emergency-link revoke-all` (ends every open link and the session of a used one; before going back to
an older release and after a restore). The link is valid for ten minutes and one use; its session is restricted, is never confirmed,
takes no place of the other sessions and ends after four hours or with the next own sign-in. Creating and using it is written to the
sign-in log and reported like any security event. Before the sign-in is handed over the command creates nothing. Its session is for everyday work: it adds no account, model or device and
changes no key, address or recipient; that works again after the normal sign-in.

## Handing the sign-in to another app: a server set up with `c31ba4e0`

The complete order for a server that runs `c31ba4e0`, on which the app that is to handle the sign-in (`<house>`, its name as `APP` in
its `app.conf`) is installed by the server scripts of CogiArt.Common. All commands on the server run as root, in one shell, line by
line. `<commit>` is the release to deliver, `<server>` the server.

**Before you start.**

- Auditus has an owner with an authenticator app (the internet mode refuses the move without one), no announced change, no waiting
  passkey and no open session of a recovery code.
- The house has started once, has **no account**, its release lists `pairing` and `owner-handover`
  (`grep '^RELEASE_COMMANDS=' /opt/<house>/current/deploy/app.conf`; a release without the word would start a second server instead of
  running the command), and its `app.conf` lets this server reach its link routes (`SAME_SERVER_PATHS`, see the README of the server
  scripts).
- `grep '^hosts:' /etc/nsswitch.conf` shows `files` as the first source.

### 1. Scripts

On the PC, in the Auditus repository checked out at `<commit>`:

```
ssh root@<server> "mkdir -p /root/hand-over /root/before-hand-over"
scp deploy/run-command.sh deploy/install-release.sh deploy/auditus-reset-owner deploy/auditus-restore deploy/backup.sh deploy/auditus-owner deploy/auditus-house-hosts root@<server>:/root/hand-over/
```

On the server:

```
cp -p /usr/local/sbin/auditus-install-release /usr/local/sbin/auditus-reset-owner /usr/local/sbin/auditus-restore /usr/local/sbin/auditus-backup /root/before-hand-over/
install -D -m 0755 /root/hand-over/run-command.sh /usr/local/lib/auditus/run-command.sh
install -m 0755 /root/hand-over/install-release.sh /usr/local/sbin/auditus-install-release
install -m 0755 /root/hand-over/auditus-reset-owner /usr/local/sbin/auditus-reset-owner
install -m 0755 /root/hand-over/auditus-restore /usr/local/sbin/auditus-restore
install -m 0755 /root/hand-over/backup.sh /usr/local/sbin/auditus-backup
install -m 0755 /root/hand-over/auditus-owner /usr/local/sbin/auditus-owner
install -m 0755 /root/hand-over/auditus-house-hosts /usr/local/sbin/auditus-house-hosts
auditus-owner --move-state; echo $?
```

Expected: `The installed release does not know these commands ...`, then `1` (the old release is still installed).
Way back: `install -m 0755 /root/before-hand-over/<file> /usr/local/sbin/<file>` for the four copies, then
`rm /usr/local/sbin/auditus-owner /usr/local/sbin/auditus-house-hosts /usr/local/lib/auditus/run-command.sh` (only after the four old
files are back: the new ones need `run-command.sh`).

### 2. Release, started once

**Before the installation, and again before the way back** (also before the move): `c31ba4e0` does not limit the access of other apps.
While a token issued for another app, or a connection or pairing code of root on this server, is valid, neither `--rollback` nor the
automatic switch back after a failed health check goes to it; after a failed check the new release then stays installed. Count both:

```
sudo -u postgres psql -d auditus -tAc "SELECT (SELECT count(*) FROM mcp_access_token WHERE issued_for IS NOT NULL AND revoked_utc IS NULL AND expires_utc > now()), (SELECT count(*) FROM app_link_client WHERE paired_by_root AND (state = 'Active' OR (state = 'Waiting' AND code_expires_utc > now())))"
```

Expected: `0|0`. Otherwise end each token of the first number with `<app>-connect auditus --answer no` (or revoke it in Auditus) and end the connections of the second
at a terminal with `auditus-owner --disconnect-all-apps` (it needs an installed release that lists `pairing`, so `c31ba4e0` itself does
not run it). The connection of step 4 counts in neither: Auditus keeps it in `app_link_source`.

On the PC: `pwsh deploy/deploy.ps1 -Ref <commit> -HideSetupLink -ServerHost root@<server> -ServerKey <key>`. The installation starts the
service, which brings the database up to date. On the server:

```
systemctl is-active auditus-api
grep '^RELEASE_COMMANDS=' /opt/auditus/current/deploy/app.conf
auditus-owner --move-state
```

Expected: `active`; `RELEASE_COMMANDS=owner-mark pairing emergency-link owner-handover`; `state=none`.

**Before the way back**, also before the move, count the access of other apps again, as before the installation.
Way back: `auditus-install-release --rollback`, then the way back of step 1.

### 3. The name of the house leads to this machine, for Auditus alone

```
house=<house>
house_host="$(cat /etc/$house/host)"
host="$(sed -n 's|^Auditus__Deployment__PublicOrigin=https://||p' /etc/auditus/auditus.env | tr -d '\r' | cut -d/ -f1)"
auditus-house-hosts "$house_host"
cat /etc/auditus/hosts
nsenter -t "$(systemctl show -p MainPID --value auditus-api)" -m cat /etc/hosts
```

Expected: `<house host> leads to this machine for Auditus now.`, then twice the same three lines (two for `localhost`, one for the
house). The script writes `/etc/auditus/hosts` (root, 0644) and the drop-in `/etc/systemd/system/auditus-api.service.d/house.conf`
(`BindReadOnlyPaths=/etc/auditus/hosts:/etc/hosts`), then restarts the service; `/etc/hosts` stays as it is. With the drop-in and
without the file the service does not start. `auditus-owner` binds the same file for its commands. The certificate of the house is
checked as for any other server, and only the calls to the house may lead to this machine.
Way back: `auditus-house-hosts --remove` (drop-in first, restart, then the file).

### 4. Pairing

```
set -o pipefail
$house-owner --pair-offer auditus --return-origin "https://$host" | auditus-owner --link-to-house; echo $?
auditus-owner --move-state --ask-house
```

Expected: `link-to-house=done`, `0`; then `state=none`, `house-link=paired`, `house-answer=holds`. `auditus` is the name Auditus gives
itself to the house; the house refuses the code under another one. The code goes through the pipe only.
From here on, "Sign out everywhere" in the house also ends the sessions in Auditus, the own ones at most once in 24 hours.
Way back: `auditus-owner --forget-same-server`, and `$house-owner --disconnect-all-apps` (this ends **every** app paired with the house;
connect each of the others again afterwards with its `<app>-join-house`).

### 5. The move

```
printf 'APP=auditus\nHOUSE_APP=%s\n' "$house" > /etc/auditus/move-sign-in.conf
chmod 0644 /etc/auditus/move-sign-in.conf
bash /usr/local/lib/kc-server/$house/move-sign-in.sh /etc/auditus/move-sign-in.conf --check
bash /usr/local/lib/kc-server/$house/move-sign-in.sh /etc/auditus/move-sign-in.conf
auditus-owner --move-state
```

Expected: `Ready: auditus can hand its sign-in to <house>. Nothing was changed.`; the run ends with
`The owner of auditus now signs in at <house>.` and, where the installed release has the emergency link, with
`If <house> cannot let the owner in: auditus-owner --emergency-link, as root at a terminal, gives a link that opens auditus once.`;
then `state=moved` and `handover=<number>`.

**When the run is cut off** (lost session, a failed command): run the same call again; it asks both apps where they stand and finishes
or undoes the move. While a move runs Auditus takes no sign-in. Once `/etc/auditus/sign-in-at-house` exists the move is decided, and
`systemctl restart auditus-api` completes it too. Never delete that file by hand. Way back: step 6.

**After the move** `auditus-install-release` allows the way back to `c31ba4e0` and warns. There only a passkey and, as far as that
release can, the other app lead in; `--move-back` and the emergency link are missing there. A newer release stays the recommended way.

### 6. Taking the sign-in back

At a terminal:

```
auditus-backup pre-deploy
auditus-owner --move-back
auditus-owner --move-back --confirm
systemctl restart auditus-api
auditus-setup-link
```

The call without `--confirm` only says what is lost (exit code 2). The confirmed one removes the owner of Auditus and ends with
`moved-back=done`; the old password never counts again. Set up a new password and an authenticator app with the link.
There is no undo: to hand the sign-in over again, move again (step 7).

### 7. A second move

The way back of step 6 also ended the connection to the house in Auditus, so Auditus never counts as paired after it. First end the
connection in the house as well (on its web page, or `$house-owner --disconnect-all-apps`, which ends **every** app paired with it;
connect each of the others again afterwards with its `<app>-join-house`). The
house must have no account, so reset its owner then:

```
$house-owner --reset-owner --confirm
systemctl restart $house
$house-owner --owner-import --check
```

Expected: `account=none`. Then **always** step 4 again, and after it step 5.
Way back: before step 5 only the pairing is new in Auditus (way back of step 4); the house's earlier account is in the backup the move
made of it.

### 8. Emergency link

When the house does not answer, at a terminal: `auditus-owner --emergency-link`. It prints a link that works once, for ten minutes,
into a restricted session. Way back: `auditus-owner --emergency-link revoke-all` (ends every open link and the session of a used one).

## Resetting every way in

While another app handles the sign-in of the installation, the same command keeps the owner: password, authenticator and recovery
codes are reset in that app, and no new setup follows. It ends the sessions, passkeys, MCP tokens, announced changes, app
connections, paired browser extensions and locks. While the sign-in is being moved it changes nothing.

```
auditus-reset-owner            # only says whether an owner exists, and which database it would touch
auditus-reset-owner --confirm  # removes password, authenticator, recovery codes, passkeys, sessions, MCP tokens, announced changes; disconnects connected apps and browser extensions; tells the app that handles the sign-in that its sessions here ended; lifts every lock
auditus-reset-owner --confirm --clear-recipient  # the same, and removes the notification recipient (bot and paired chat)
systemctl restart auditus-api  # --confirm deleted the old setup code file; the start writes a new code to /var/lib/auditus/setup-code.txt
auditus-setup-link             # shows the new setup link
```

A confirmed reset counts only with exit code 0 and the last line `owner-reset=done` (also for `auditus-instance reset-owner` and
`Reset-AuditusOwner.ps1`); a release from before that line makes the script report an error, so renew the script only together with
such a release. It runs the API's own command `--reset-owner` as the service user with the service's environment. Notes, mailboxes and **every
setting stay**, also those a stranger who was signed in may have changed; only the colour theme and the UI language go with the
owner and come back from the browser of the next sign-in. After the new setup check: the notification recipient
(Settings, "Notifications"; a stranger's bot would receive every later alert, so after a takeover use `--clear-recipient`, which
removes it before the reset is logged, and pair your own again), the AI providers and their addresses (Settings, "AI"; an address
of a stranger receives the notes), the accounts and the MCP settings. Connected apps were disconnected (the app is told the next time
it asks and drops its copy); after a takeover also replace the keys at the providers. In the internet mode the link address of the messages is
always the public origin; in the local mode it is the address Auditus listens on; the web UI has no field for it.

A sign-in with a recovery code is restricted (see "Recovery restriction" in `docs/api.md`): it can add a passkey, but it can change
the password, the authenticator, the recovery codes or remove a passkey only 48 hours after announcing it, and it cannot touch the
recipient, the AI providers, MCP or the other sessions. A sign-in with an older passkey or with the password and an app code cancels
every announcement and then shows, in that session only, what it cancelled until the owner confirms it; a session that was already open shows them in a banner with "Das war ich nicht, alle abbrechen"; without any session
the page `/cancel-changes`, linked from every announcement and reminder alert, cancels with a current app code (the sign-in page has no
such button since 2026-12-11). Reminders come 24 hours after an announcement and 2 hours before its wait ends. Only when the owner has neither a passkey nor the app is the reset above the way back. An owner who set up with a passkey has no
app: he cancels by signing in with that passkey, and the last passkey cannot be removed while no app is connected (409).

## Backups and restore

- Nightly at about 02:30 UTC (`auditus-backup.timer`) and before every deployment: `pg_dump` (custom format) encrypted with `age` to
  the public key in `/etc/auditus/backup-recipient.txt`, written to a temporary name and renamed when complete, 14 days kept. Next
  to each dump the key ring folder goes into `<name>.keyring.tar.age` (same key). Once the private key is gone from the server, the
  server cannot open its own backups. The key ring certificate, its password and `setup-code.txt` are never part of a backup.
- Fetch daily to the owner's PC: `deploy/fetch-backup.ps1` as the server user `auditus-fetch` (its key can only run
  `auditus-fetch-serve`: `newest`, `dump <name>`, `keyring <name>`; no shell, no forwarding, no write access), newest backup only,
  sizes checked, 60 days kept locally in `%USERPROFILE%\CogiArt.Auditus.Backups`. Register it as a scheduled task (not done automatically):
  ```
  $action  = New-ScheduledTaskAction -Execute 'pwsh.exe' -Argument '-NoProfile -File "C:\SourceCode\CogiArt.Auditus\deploy\fetch-backup.ps1"'
  $trigger = New-ScheduledTaskTrigger -Daily -At 09:00
  Register-ScheduledTask -TaskName 'Auditus backup fetch' -Action $action -Trigger $trigger -Settings (New-ScheduledTaskSettingsSet -StartWhenAvailable)
  ```
- While a restore is not finished (`/etc/auditus/restore-pending`) or another server script holds the lock `/run/kc/auditus.lock`
  (`auditus-backup`, `auditus-install-release`, `auditus-restore`), `auditus-backup` fails and neither writes nor removes a backup.
- Always restore a backup with `auditus-restore`, never by hand or only as an image.
- The steps `auditus-restore` runs (below), to understand and check it (on the server, as root, with the private key brought from the
  password manager into `/root/identity.txt`). Nothing is overwritten: the backup goes into a new database and a new key ring folder,
  which then take the place of the present ones.
  ```
  cd /root
  umask 077
  t=$(date -u +%Y%m%d%H%M%S)
  age --decrypt --identity identity.txt /srv/auditus/backups/<name>.dump.age > restore.dump
  age --decrypt --identity identity.txt /srv/auditus/backups/<name>.keyring.tar.age > keyring.tar
  runuser -u postgres -- psql -v ON_ERROR_STOP=1 -c "CREATE DATABASE auditus_new_$t OWNER auditus ENCODING 'UTF8' TEMPLATE template0" -c "REVOKE CONNECT ON DATABASE auditus_new_$t FROM PUBLIC"
  runuser -u auditus -- pg_restore --no-owner --no-privileges --exit-on-error --dbname=auditus_new_$t < restore.dump
  runuser -u auditus -- mkdir -m 0700 /var/lib/auditus/keyring.new-$t
  runuser -u auditus -- tar -xf - -C /var/lib/auditus/keyring.new-$t --strip-components=1 keyring < keyring.tar
  touch /etc/auditus/restore-pending
  sync /etc/auditus/restore-pending /etc/auditus
  systemctl stop auditus-api
  runuser -u postgres -- psql -v ON_ERROR_STOP=1 -c "BEGIN; ALTER DATABASE auditus RENAME TO auditus_before_$t; ALTER DATABASE auditus_new_$t RENAME TO auditus; COMMIT;"
  runuser -u auditus -- mv -T /var/lib/auditus/keyring /var/lib/auditus/keyring.before-$t
  runuser -u auditus -- mv -T /var/lib/auditus/keyring.new-$t /var/lib/auditus/keyring
  systemd-run --quiet --wait --pipe --collect --unit=auditus-restore-command --uid=auditus --gid=auditus-proxy \
    --property=SupplementaryGroups=auditus --property=UMask=0077 --property=RuntimeDirectory=auditus --property=RuntimeDirectoryMode=0750 \
    --property=EnvironmentFile=/etc/auditus/auditus.env --property=EnvironmentFile=/opt/auditus/current/release.env \
    --property=WorkingDirectory=/opt/auditus/current/api --setenv=ASPNETCORE_ENVIRONMENT=Production --setenv=HOME=/var/lib/auditus \
    --setenv=Urls=http://unix:/run/auditus/api.sock /usr/bin/dotnet /opt/auditus/current/api/CogiArt.Auditus.Api.dll --after-restore --confirm
  ```
  Go on only when the last line it printed is `after-restore=done`. Then:
  ```
  rm /etc/auditus/restore-pending
  shred -u identity.txt restore.dump keyring.tar
  systemctl start auditus-api
  ```
  A restore brings back the access data as it was at the time of the backup: password, authenticator app, passkeys, recovery
  codes and sessions. A passkey or authenticator app removed after the backup works again. The command `--after-restore` ends
  every sign-in, token of an AI tool, connected app, browser extension device and emergency link before the service starts. It also turns
  "External AI tools (MCP)" off and writes a lasting no for Ratio, because both may have been decided after the backup. The connection
  to an app that handles the sign-in stays, but no longer counts as one made on this server. After the start, sign in, check the password and the passkeys, change what is out of
  date, and delete `auditus_before_<time>` and `keyring.before-<time>` only after that.
  The stored secrets of a restored database open only with the key ring of the same backup and the certificate (on a new server from
  the password manager: `/etc/auditus/keyring-certificate.pfx` and its password line in `auditus.env`).

### Restore with one command

`auditus-restore <dump.age> <keyring.tar.age> <identity file>` (as root) restores one backup and ends what it brings back. It is
installed by `server-setup.sh`; on an existing server see "Delivering the restore command to a running server". It needs a release
whose `RELEASE` holds the line `after-restore`.

It holds the lock of the Auditus server scripts for its whole run and refuses when systemd has not read the present
`auditus-api.service` or when `auditus-restore-command.service` of an earlier run still runs.

1. While the API keeps running, the dump goes into a new database `auditus_new_<time>` and the key ring into
   `/var/lib/auditus/keyring.new-<time>`. It first checks the free disk space for both. A failure here changes nothing.
2. It backs up the present state (`auditus-backup pre-deploy`, which removes no older backup here; not after an unfinished run, and a failure is only reported),
   writes `/etc/auditus/restore-pending` to disk, stops the API, renames both databases in one transaction and moves both key ring
   folders. The present ones become `auditus_before_<time>` and `keyring.before-<time>`.
3. As the service user, in the unit `auditus-restore-command.service`, it asks the release `--check-key-ring` and runs `--after-restore --confirm`: the start check of a start (the
   key ring gets no new key), the migration, then in one transaction every sign-in, token of an AI tool, connected app and browser
   extension device ends, waiting link and pairing codes, announced changes and passkeys that were still in their wait are deleted
   (a passkey confirmed shortly before may be among them), the credential version is raised and "External AI tools (MCP)" goes off; after
   it every app root may connect gets a lasting no.
   Each counts as done only with its fixed answer (`yes`; the last line `after-restore=done`) **and** exit code 0, because
   `systemd-run --wait` reports 0 for a command ended by SIGTERM.
4. When both succeed it removes the marker and starts the API. When one fails or the script is interrupted (Ctrl-C, SIGTERM), it
   first stops that unit and waits for its end, then swaps back what is really there, removes the marker and starts the
   API as before; the restored copy stays as `auditus_failed_<time>` and `keyring.failed-<time>`.

A backup made by a newer release is refused in step 3 and swapped back; install that release, then run the command again.

It deletes no old database and no old key ring. At the end it lists them; delete them by hand only after you checked that Auditus
works (`runuser -u postgres -- dropdb <name>`, `rm -rf /var/lib/auditus/<folder>`).

While the marker exists `auditus-api.service` does not start (`ConditionPathExists`), also after a reboot, and
`auditus-install-release` installs nothing. **When a run was interrupted** (power loss, a killed session), run the command again with
the same backup. When such a second run fails too, the marker stays and the API stays stopped, because what was there before that run
may be a restored state whose sign-ins were not ended. **When the swap back fails**, the unit does not stop or the state cannot be read, the marker stays as well. The way out by hand,
if no backup restores: take the state from before the first run (the oldest `auditus_before_<time>` of these runs and its
`keyring.before-<time>`), rename and move them back to `auditus` and `keyring` (the statements of the restore steps above, in the other
direction), run the `--after-restore --confirm` command shown there, remove the marker, start `auditus-api`.

When the installed release lists `pairing` in `RELEASE_COMMANDS` of its `deploy/app.conf`, the script then runs `--forget-same-server` in
the same unit behind `/usr/local/lib/auditus/run-command.sh`: a connection to another app no longer counts as one of this server and is
paired anew. Exit code 0 or 9 (no such side) goes on, any other undoes the restore. It
does not migrate; `--after-restore` did that before it, so exit code 4 (database not ready) has a message of its own. Without the word it is not called, because an older
release would start a server instead; the script says so. By hand the same command follows `--after-restore --confirm`.

`--after-restore` without `--confirm` only lists what would end and changes nothing. Password, authenticator app, the other passkeys
and the recovery codes stay; change what is out of date and generate new recovery codes, because used ones may be valid again.

### Delivering the restore command to a running server

For a server set up before the restore command. Units and scripts do not come with a release. `<commit>` is the commit to deliver,
`<server>` the server. The workflow `auditus-linux-server` must be green for `<commit>` first.

On the PC, in the Auditus repository (checked out at `<commit>`):

```
ssh root@<server> "mkdir -p /root/after-restore /root/before-after-restore"
scp deploy/systemd/auditus-api.service deploy/install-release.sh deploy/auditus-restore deploy/backup.sh root@<server>:/root/after-restore/
```

On the server, as root, line by line. Keep today's files first:

```
cp -p /etc/systemd/system/auditus-api.service /usr/local/sbin/auditus-install-release /usr/local/sbin/auditus-backup /root/before-after-restore/
ls /root/before-after-restore
```
Expected: `auditus-api.service  auditus-backup  auditus-install-release`.

Unit:

```
install -m 0644 /root/after-restore/auditus-api.service /etc/systemd/system/auditus-api.service
systemctl daemon-reload
grep -c '^ConditionPathExists=!/etc/auditus/restore-pending$' /etc/systemd/system/auditus-api.service
systemctl is-active auditus-api
```
Expected: `1`, then `active`.

`auditus-install-release`:

```
install -m 0755 /root/after-restore/install-release.sh /usr/local/sbin/auditus-install-release
grep -c 'restore-pending' /usr/local/sbin/auditus-install-release
```
Expected: `2`.

`auditus-backup`:

```
install -m 0755 /root/after-restore/backup.sh /usr/local/sbin/auditus-backup
grep -c 'restore-pending' /usr/local/sbin/auditus-backup
```
Expected: `2`.

`auditus-restore`:

```
install -m 0755 /root/after-restore/auditus-restore /usr/local/sbin/auditus-restore
/usr/local/sbin/auditus-restore; echo $?
```
Expected: `Usage: auditus-restore <dump.age> <keyring.tar.age> <identity file>`, then `2`.

The package, on the PC: `pwsh deploy/deploy.ps1 -Ref <commit> -HideSetupLink`. Expected last lines: `Installed auditus-<date>-<time>-<commit>.`
and `Release archive: …`. Then on the server:

```
grep '^after-restore ' /opt/auditus/current/RELEASE
systemctl is-active auditus-api
test ! -e /etc/auditus/restore-pending && echo no-marker
```
Expected: `after-restore 1`, `active`, `no-marker`.

**Way back.** The old unit and the old `auditus-install-release` do not know the marker, so first:

```
test ! -e /etc/auditus/restore-pending && echo no-marker
```
Without `no-marker`, stop here and finish the restore. Otherwise, the release first (a database migration is not rolled back), then
the files:

```
auditus-install-release --rollback
install -m 0644 /root/before-after-restore/auditus-api.service /etc/systemd/system/auditus-api.service
install -m 0755 /root/before-after-restore/auditus-install-release /usr/local/sbin/auditus-install-release
install -m 0755 /root/before-after-restore/auditus-backup /usr/local/sbin/auditus-backup
rm /usr/local/sbin/auditus-restore
systemctl daemon-reload
systemctl restart auditus-api
systemctl is-active auditus-api
```
Expected: `Rolled back to auditus-<date>-<time>-<commit>.` and `active`.

## Certificate of the key ring

`deploy/create-keyring-certificate.sh` (run by `server-setup.sh`) makes a self-signed RSA 4096 certificate (20 years; Data Protection
does not check the period), PKCS#12 with a random password, and writes path and password into `auditus.env`. It never replaces an
existing certificate: a new one would leave every stored secret (mailbox passwords, provider keys, authenticator) unreadable.
Auditus does not start in the internet mode without it, or with a key in the key ring folder that no certificate protects.

**After a start with a wrong certificate.** When the ring holds keys of another certificate, the start is refused and leaves the folder as
it was; the unit keeps restarting a refused service (`Restart=on-failure`). First `systemctl stop auditus-api`. What to do then
depends on whether Auditus ever started successfully on this server. In both cases delete nothing.

- **Never started successfully** (nothing is stored yet; a start that failed after the start check can have written a key): move every
  `key-*.xml`, if there is one, into a folder beside the ring, then `systemctl start auditus-api`.
- **Established server** (Auditus ran, stored values exist): put the old certificate and its password line back, then
  `systemctl start auditus-api`. Nothing has to be moved.
- **Established server, still refused with the old certificate:** a release from before the pin of 2026-12-25 (`docs/klacks-divergences.md`)
  wrote a key under the wrong certificate at every such start. Stop the service, move **all** key files written while the wrong
  certificate was configured (go by the file times), and only those, into a folder beside the ring, then start it. **Never move the
  older key files: without them the stored mailbox passwords and AI keys cannot be read any more.**

## Measuring speech

On the server (inside, with the key):

```
key=$(sed -n 's/^Stt__ApiKey=//p' /etc/auditus/stt.env)
time curl -fsS -o /tmp/s.wav -H "Authorization: Bearer $key" -H 'Content-Type: application/json' \
  -d '{"input":"Guten Morgen, hier ist deine Zusammenfassung.","voice":"supertonic:F1","language":"de"}' http://127.0.0.1:5095/v1/audio/speech
time curl -fsS -H "Authorization: Bearer $key" -F file=@/tmp/s.wav -F language=de http://127.0.0.1:5095/v1/audio/transcriptions
unset key
```

The first call after a start or after `Stt:IdleUnloadSeconds` (300 s) also loads the model; measure twice.

## Checking from outside

From any computer that is not on the allowlist: `curl -sS -o /dev/null -w '%{http_code}\n' https://<host>/` gives 403 (also with
`-4`, `-6` and against the bare addresses, where no certificate matches).
`https://<host>/mcp` gives 404 from every other computer, allowlisted or not. On the server `ss -tlnp` shows only 22, 80 and 443 on
public addresses (TCP; no UDP 443); 5095 (Stt) listens on loopback only and the API on no TCP port at all; the API, PostgreSQL and
the Caddy admin API listen on unix sockets only. Through the socket:
`curl -sS -o /dev/null -w '%{http_code}\n' --unix-socket /run/auditus/api.sock -H 'Host: <host>' http://auditus/api/session` gives 200 as
root or as `caddy` (`runuser -u caddy -- curl ...`) and "Permission denied" for any other user (`runuser -u auditus-stt -- curl ...`).

## Health and version on the server

`/health` answers anonymously `Healthy` (200) or `Unhealthy` (503) and nothing else (`docs/api.md`, "Health and version"). Caddy has
no path rules, so it is reachable exactly like `GET /api/session`: only from the addresses of the allowlist, every other client gets
Caddy's 403; nothing new is exposed. On the server: `curl -sS --unix-socket /run/auditus/api.sock -H 'Host: <host>' http://auditus/health`.
A Linux release of `deploy/build-release.sh` is not stamped with a product version: `GET /api/version` and the MCP server info
answer `0.0.0-dev` there until the server gets a product version scheme.

## Windows bundle (installer package P2)

`deploy/windows/build-windows-bundle.ps1` (Windows PowerShell 5.1 or PowerShell 7, from a clean checkout) builds the unsigned bundle
folder `auditus-<version>-<rid>` for `win-x64` or `win-arm64`: `app\` (the API, framework-dependent, stamped with `-p:Version`, with the
UI in `wwwroot\` and the vault extension's Chromium and Firefox zips from its store build in `vault-extension\`), `stt\` (Klacks.Stt at `v<deploy/stt-version>`, which must be the commit of
`deploy/stt-commit`) and `RELEASE` (with `common <commit>`, the pinned CogiArt.Common; the script initialises the submodule when
needed and stops when the checked-out library is not the gitlink commit). No WhatsApp helper, no `auditus-sm`, no updater yet (package P7). `deploy/windows/Assert-PeMachine.ps1`
(a copy of the Klacks gate) stops the build when a PE file does not match the runtime identifier. The workflow
`.github/workflows/auditus-windows-bundle.yml` (manual only, no secrets) builds both on native runners and runs the .NET tests;
its build and test jobs check out the submodule (`submodules: true`, public repository).
The ZIP, its hash and the signing follow in package P6. Example:
`powershell -NoProfile -ExecutionPolicy Bypass -File deploy\windows\build-windows-bundle.ps1 -Rid win-arm64 -Version 1.0.0 -OutputDirectory C:\build\auditus`.
The install scripts for such a bundle (package P3) and what they set up: [`windows-installation.md`](windows-installation.md).
