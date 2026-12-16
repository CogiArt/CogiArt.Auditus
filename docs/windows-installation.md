# Distill on a Windows PC (installer package P3, draft)

Status 2026-12-15: the install scripts exist and are checked as text and under Windows PowerShell 5.1, the real installation runs only
in the manual CI job `install` of `.github/workflows/distill-windows-bundle.yml` (not yet run). There is no setup EXE yet (package P4);
nothing here is meant for end users before it. Design: spec `2026-12-14-klacks-distill-windows-installer-design.md` in the super
repository, sections 3 to 6 and 12.

## What gets installed

| | Value |
|---|---|
| Program folder | `C:\Program Files\KlacksDistill` (`versions\<x.y.z>\{app,stt}`, junction `current`, `pgsql`) |
| Data folder | `C:\ProgramData\KlacksDistill` (`config`, `config\secrets`, `keyring`, `helpers`, `logs`, `backups`, `admin`, `pgdata`, `stt-models`, `setup`) |
| Scripts kept after the installation | `C:\Program Files\KlacksDistill\scripts` (`Open-Distill.ps1`, `Reset-DistillOwner.ps1`, `Get-DistillDiagnostics.ps1`, `DistillInstallCommon.ps1`) |
| Service API | `KlacksDistill`, account `NT SERVICE\KlacksDistill`, `http://127.0.0.1:5080/` (fixed) |
| Service database | `KlacksDistillPostgres`, account `NT AUTHORITY\NetworkService`, PostgreSQL 19 on `127.0.0.1`, first free port from 5470 |
| Service speech | `KlacksDistillStt`, account `NT SERVICE\KlacksDistillStt`, `http://127.0.0.1:5095/`, no key, loopback only |
| Service updater | `KlacksDistillUpdater`: name reserved, comes with package P7 |
| Event log sources | `Klacks.Distill.Api` (removed on uninstall), `Klacks.Stt` (shared with Klacks, kept) |

The API gets its settings from the service environment (no secret there): `Urls`, `DISTILL_SECRETS_DIRECTORY`,
`Security__KeyRingPath`, `Security__KeyRingCertificatePath`, `Helpers__DataPath`, `Distill__Speech__LocalSttUrl`, `Distill__TimeZoneId`
(the Windows time zone of the PC, written again on every install), `Distill__Deployment__RequireSetupCode=true` and
`Distill__Deployment__SetupCodePath` (`setup\setup-code.txt`). The secrets are files in `config\secrets` (key per file):
`ConnectionStrings__Default` and `Security__KeyRingCertificatePassword`; the key ring certificate is `config\keyring-certificate.pfx`.
As a Windows service the API refuses relative folder settings (its working folder is `C:\Windows\System32`).

Rights are set by SID (never by account name, which is localised): data folder SYSTEM and Administrators only, the API and speech
accounts may only open the folder itself; `config` and `config\secrets` API read; `keyring`, `helpers`, `logs` API modify; `pgdata`
SYSTEM, Administrators, NetworkService; `stt-models` speech modify; `backups` and `admin` SYSTEM and Administrators; `setup` SYSTEM and Administrators full, API modify, read
for single user accounts (see "First setup"). Every folder is
owned by the Administrators group and created with its rights in one step; a folder that already exists as a link or belongs to
another account is refused (any user may create folders in `C:\ProgramData`). The uninstaller deletes with `rd`, which removes a link
as a link and never enters its target.

The database has two roles: the superuser `postgres` (password only in `admin\postgres-superuser-password`, used by the installer)
and `distill`, the API's role, which owns the database `distill` but is no superuser (a superuser could start programs as the
database service through `COPY ... PROGRAM`).

## Scripts (`deploy/windows`, Windows PowerShell 5.1)

- `Save-DistillPayload.ps1 -Rid win-x64|win-arm64 -OutputDirectory <dir>`: PostgreSQL 19 by the pin `postgres.json` (x64: EDB zip,
  arm64: engine zip of the Klacks.Api release `postgres-engine-19.0-pgvector0.8.7-r2`, both SHA-256 checked) and `vc_redist.<arch>.exe`
  (valid Authenticode signature by Microsoft Corporation, original file name `VC_redist`). Build machines only; the install script never downloads.
- `Install-Distill.ps1 -BundleDirectory <bundle> -PostgresDirectory <pgsql> [-VcRedistPath <exe>] [-RuntimeMinimum 10.0.N]`
  (elevated): checks everything first (bundle, processor, .NET 10 and ASP.NET Core 10 runtime, ports 5080/5095, database version, key
  ring and certificate together), then installs and waits for `/health`. An x64 bundle is refused on an ARM64 PC. Running it again
  with the same version keeps the database, its port, the secrets and the certificate and restarts the services with fresh settings;
  another installed version is refused (until the updater exists: uninstall, which keeps the data, then install).
- `Install-DistillPackage.ps1`: entry point of a package folder (`bundle\`, `pgsql\`, `vc_redist.<arch>.exe`, `scripts\`), asks for
  administrator rights (the elevated window gets every parameter of the call; the first one waits for it and ends with its exit
  code), writes `Distill-Installation-Report-*.txt`.
- `Uninstall-Distill.ps1 [-RemoveData] [-LogPath <file>]`: removes the services, the event log source of Distill and the program
  folder; ends only processes that run from the program folder (Klacks' own `Klacks.Stt` is never touched). The data stays unless
  `-RemoveData`; key ring, certificate and database always stay or go together. .NET and the Visual C++ runtime stay.
- `Get-DistillDiagnostics.ps1 [-OutputPath <file>]`: read-only report (services, accounts, ports, `/health`, runtimes, folder rights,
  names of the secret files, event log warnings), no secret.
- `Open-Distill.ps1 [-PrintUrlOnly]`: the launcher (Start menu entry of P4), run as the signed-in user; see "First setup".
- `Reset-DistillOwner.ps1 [-Reset [-ClearRecipient] [-SetupReaderSid <sid>]]` (elevated): `Klacks.Distill.Api.exe --reset-owner` with
  the service environment; a confirmed reset sets the rights of `setup` back to the base plus read for one account (`-SetupReaderSid`,
  else the account that runs it) and restarts the service. Then open Distill from the Start menu: the setup opens with a new code.

- `ci\*.ps1`: steps of the CI install job only (lay out the package, check the installation, take the state a re-install must keep,
  install again, uninstall twice); never part of a package.

Folder names, the health address and the ready marker are defined once in `DistillInstallCommon.ps1` (`Get-DistillLayout`,
`Get-DistillHealthUrl`). No script that runs on the installing PC downloads anything; its only web request is the local health
check (guard test `WindowsInstallScriptsGuardTests`).

## First setup and the setup code

The API runs with `RequireSetupCode`: 127.0.0.1 answers every user account of the PC, so the first setup needs the one-time setup code
also here. The API writes it to `C:\ProgramData\KlacksDistill\setup\setup-code.txt`; `Open-Distill.ps1` reads it and opens
`/setup#code=<code>`.

- Who may read the code: SYSTEM and Administrators, the API account (it writes and renews the file), and the user accounts that got a
  read entry: the account that ran the installation (or `-SetupReaderSid`), and every account that `Open-Distill.ps1 -GrantSetupRead`
  added after one Windows prompt. Only SIDs of existing user accounts are accepted there (shape `S-1-5-21-...` or `S-1-12-1-...`,
  relative id at least 1000, and Windows names the SID a user, not a group).
- Running the installation again keeps only the allow entries on `setup` whose SID has the user shape (`S-1-5-21-...` or
  `S-1-12-1-...`, relative id at least 1000; Windows is not asked, so a created group of that shape would stay). Every other entry is
  dropped, deny entries and built-in groups included, and the base entries are written again. `Reset-DistillOwner.ps1 -Reset` drops the user read entries too.
- The launcher opens nothing when another program holds port 5080: it compares every listener on the port with the process of the
  service `KlacksDistill` (`Get-NetTCPConnection`, `Win32_Service`, both without administrator rights) before it reads the code.
- Started elevated (UAC off, an administrator console), the launcher never starts Edge itself: it hands the address to `explorer.exe`,
  which opens it in the default browser of the user's desktop, without the app window.

Residual risks (accepted):

- The block after 6 wrong setup codes holds for 15 minutes for everybody on the PC, also with the right code, and any user of the PC
  can cause it. Wait the 15 minutes, or run `Reset-DistillOwner.ps1 -Reset` as administrator: the restart of the service lifts the
  block (the count is kept in memory only).
- The code stays on the command line of the Edge window as long as that window runs. Other standard users cannot read another user's
  process command line; administrators can, but they can read the code file anyway.
- Between the port check and the start of the browser another program could take the port only if the service stopped in that moment.

## Not yet verified

- The whole installation on a real Windows (only the CI job will show it): virtual accounts reaching their folders through the closed
  data folder, the event log under a virtual account, PostgreSQL under NetworkService in `C:\ProgramData\KlacksDistill\pgdata`, the
  first start within the start timeout of the service manager (the API migrates the database before it reports "running").
- Creating folders with the Administrators group as owner (needs elevation, never run outside CI), the role and database set-up with
  the separate superuser, initdb reading its password file from the admin folder, and a second install passing the folder checks.
- `Klacks.Stt` registers its Windows service as `KlacksStt` internally; for a service of its own process Windows ignores that name
  (expected, to be confirmed by the CI job).
