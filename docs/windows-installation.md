# Auditus on a Windows PC (installer packages P3 and P4, draft)

Status 2026-12-16: the setup program (package P4) and the install scripts below it are built and installed only in the manual CI
gate `.github/workflows/auditus-windows-bundle.yml`; nothing is signed yet (signing is package P6) and nothing here is offered to end
users before that. Design: spec `2026-12-14-cogiart-auditus-windows-installer-design.md` in the super repository, sections 3 to 6, 10
and 12.

## Setup program (P4)

Normal users install with the setup; the scripts of the next sections stay the expert path (a package folder and
`Install-AuditusPackage.ps1`).

| Setup | Content |
|---|---|
| `Auditus-Setup-win-x64.exe`, `Auditus-Setup-win-arm64.exe` | web flavour: when the PC lacks the .NET runtime, the setup downloads the pinned Microsoft installers from `builds.dotnet.microsoft.com` and checks their SHA-256 |
| `Auditus-Setup-Store-win-x64.exe`, `Auditus-Setup-Store-win-arm64.exe` | store flavour: carries the Microsoft runtime installers and never downloads |

Built by `deploy/windows/New-AuditusPackage.ps1 -Rid <rid> -BundleDirectory <bundle> -OutputDirectory <dir> -Flavour web|store
-BuildInstaller` with Inno Setup 6.4 or newer (`deploy/windows/installer/Auditus.iss`; 6.4 protects the temporary folder of the setup
against other users; the package script and the setup script both refuse an older one). The package build pins the runtime with
`Get-AuditusRuntimePin.ps1`: latest release of the channel 10.0 from Microsoft's `releases.json`, the installers of the ASP.NET Core
Runtime and the .NET Runtime downloaded, Microsoft's SHA-512 compared, the Authenticode signature valid with the organisation
`Microsoft Corporation` (the signer's name is `.NET`), the pin written to `runtime.json`. Every pin value is checked for its shape
(version `x.y.z`, plain file names, SHA-256 of 64 hex digits, address on `builds.dotnet.microsoft.com`) by the package script and
again by the setup script before the build. `-SignToolCommand` is the empty hook for P6; without it the setup is unsigned.

The .NET threshold is the minimum of the bundle's `RELEASE` (the version the app was built against), the same rule as
`Install-Auditus.ps1`; the pin is only the install source. A PC whose runtime is at or above that minimum installs nothing and needs no
internet connection, also with the web setup. Offline and without the runtime, the web setup stops before any change (exit code 7,
"the .NET runtime could not be downloaded"); the store setup then works, because it carries the installers.

What the setup does, in this order:

1. Refuses the wrong Windows: the x64 setup runs only on x64 Windows (not on ARM64, also not under emulation), the arm64 setup only on
   ARM64; Windows 10 1809 or newer; administrator rights. Refuses another installed version of Auditus (until the updater exists:
   uninstall, which keeps the data, then install).
2. Before any change: the setup folder must be `C:\Program Files\CogiArtAuditusSetup` (a `/DIR=` elsewhere is refused); ports 5080
   and 5095 must be free or held by Auditus' own services (`Test-AuditusSetupPorts.ps1`); the .NET runtime is checked by
   `Test-AuditusSetupRuntime.ps1`. A missing runtime is installed: the ASP.NET Core Runtime installer first, then the .NET Runtime
   installer, because the ASP.NET Core Runtime installer does not bring `Microsoft.NETCore.App` (seen in the CI gate); each
   `/install /quiet /norestart`, once `/repair` when the framework is still missing afterwards, the check script run again after each
   one. A refusal here ends the setup with exit code 7 and changes nothing of Auditus.
3. Copies the package to a temporary folder and runs `Install-AuditusPackage.ps1 -Unattended`; the report
   `Auditus-Installation-Report-*.txt` stays in `C:\Program Files\CogiArtAuditusSetup\reports`, a folder only SYSTEM and the
   administrators can read (it names folders, accounts and ports). A failed installation names the report on its last page.
4. Last page: "Open Auditus" (ticked) starts the launcher as the signed-in user (`runasoriginaluser`), never as administrator and never
   in a silent setup. The Start menu entry "Auditus" for all users runs the same command: the 64-bit `conhost.exe --headless` with the
   64-bit Windows PowerShell on `C:\Program Files\CogiArtAuditus\scripts\Open-Auditus.ps1`.

Every script that runs elevated (and the launcher) first sets `PSModulePath` to the machine's value, so it never loads a module of the
calling user or of PowerShell 7. Role passwords reach `psql` only through standard input, and what `psql` prints is written to the
report with every password replaced by `***`.

Uninstalling: Windows settings, Apps, Auditus. The uninstaller asks whether to remove the data as well (default No) and runs
`Uninstall-Auditus.ps1` (with `-RemoveData` on Yes). Silent: `unins000.exe /VERYSILENT` keeps the data, `/REMOVEDATA` removes it.

Silent installation: `Auditus-Setup-win-x64.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=<file>`. Exit codes: 0 installed;
1 refused at the start or the install script failed (see the report); 2 cancelled; 7 refused before any change (setup folder, port,
runtime).

The setup's own files (uninstaller, icon, reports) are in `C:\Program Files\CogiArtAuditusSetup`, apart from the program folder,
because `Uninstall-Auditus.ps1` deletes the program folder as a whole.

Who may read the setup code after the setup: the setup passes no `-SetupReaderSid`, so the reader is the account the elevated setup
runs as. A user who installs with an administrator account of their own is that reader. A standard user who typed an administrator's
password (over-the-shoulder) is not: the reader is the administrator, and the standard user's first start from the Start menu asks
once for administrator permission (`-GrantSetupRead`), see "First setup". Passing the original user would need the user's SID from
the unelevated part of the setup; not done, because the one Windows prompt covers it.

## What gets installed

| | Value |
|---|---|
| Program folder | `C:\Program Files\CogiArtAuditus` (`versions\<x.y.z>\{app,stt}`, junction `current`, `pgsql`) |
| Data folder | `C:\ProgramData\CogiArtAuditus` (`config`, `config\secrets`, `keyring`, `helpers`, `logs`, `backups`, `admin`, `pgdata`, `stt-models`, `setup`) |
| Scripts kept after the installation | `C:\Program Files\CogiArtAuditus\scripts` (`Open-Auditus.ps1`, `Reset-AuditusOwner.ps1`, `Get-AuditusDiagnostics.ps1`, `AuditusInstallCommon.ps1`) |
| Service API | `CogiArtAuditus`, account `NT SERVICE\CogiArtAuditus`, `http://127.0.0.1:5080/` (fixed) |
| Service database | `CogiArtAuditusPostgres`, account `NT AUTHORITY\NetworkService`, PostgreSQL 19 on `127.0.0.1`, first free port from 5470 |
| Service speech | `CogiArtAuditusStt`, account `NT SERVICE\CogiArtAuditusStt`, `http://127.0.0.1:5095/`, no key, loopback only |
| Service updater | `CogiArtAuditusUpdater`: name reserved, comes with package P7 |
| Event log sources | `CogiArt.Auditus.Api` (removed on uninstall), `Klacks.Stt` (shared with Klacks, kept) |

The API gets its settings from the service environment (no secret there): `Urls`, `AUDITUS_SECRETS_DIRECTORY`,
`Security__KeyRingPath`, `Security__KeyRingCertificatePath`, `Helpers__DataPath`, `Auditus__Speech__LocalSttUrl`, `Auditus__TimeZoneId`
(the Windows time zone of the PC, written again on every install), `Auditus__Deployment__RequireSetupCode=true` and
`Auditus__Deployment__SetupCodePath` (`setup\setup-code.txt`). The secrets are files in `config\secrets` (key per file):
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
and `auditus`, the API's role, which owns the database `auditus` but is no superuser (a superuser could start programs as the
database service through `COPY ... PROGRAM`).

## Scripts (`deploy/windows`, Windows PowerShell 5.1)

- `Save-AuditusPayload.ps1 -Rid win-x64|win-arm64 -OutputDirectory <dir>`: PostgreSQL 19 by the pin `postgres.json` (x64: EDB zip,
  arm64: engine zip of the CogiArt.Atrium release `postgres-engine-19.0-pgvector0.8.7-r2`, both SHA-256 checked) and `vc_redist.<arch>.exe`
  (valid Authenticode signature by Microsoft Corporation, original file name `VC_redist`). Build machines only; the install script never downloads.
- `Install-Auditus.ps1 -BundleDirectory <bundle> -PostgresDirectory <pgsql> [-VcRedistPath <exe>] [-RuntimeMinimum 10.0.N]`
  (elevated): checks everything first (bundle, processor, .NET 10 and ASP.NET Core 10 runtime, ports 5080/5095, database version, key
  ring and certificate together), then installs and waits for `/health`. An x64 bundle is refused on an ARM64 PC. Running it again
  with the same version keeps the database, its port, the secrets and the certificate and restarts the services with fresh settings;
  another installed version is refused (until the updater exists: uninstall, which keeps the data, then install).
- `Install-AuditusPackage.ps1`: entry point of a package folder (`bundle\`, `pgsql\`, `vc_redist.<arch>.exe`, `scripts\`), asks for
  administrator rights (the elevated window gets every parameter of the call; the first one waits for it and ends with its exit
  code), writes `Auditus-Installation-Report-*.txt`.
- `Uninstall-Auditus.ps1 [-RemoveData] [-LogPath <file>]`: removes the services, the event log source of Auditus and the program
  folder; ends only processes that run from the program folder (Klacks' own `Klacks.Stt` is never touched). The data stays unless
  `-RemoveData`; key ring, certificate and database always stay or go together. .NET and the Visual C++ runtime stay.
- `Get-AuditusDiagnostics.ps1 [-OutputPath <file>]`: read-only report (services, accounts, ports, `/health`, runtimes, folder rights,
  names of the secret files, event log warnings), no secret.
- `Open-Auditus.ps1 [-PrintUrlOnly]`: the launcher (Start menu entry of the setup), run as the signed-in user; see "First setup".
- `Test-AuditusSetupPorts.ps1 -ResultPath <file>`, `Test-AuditusSetupRuntime.ps1 -ReleasePath <RELEASE> -ResultPath <file>`,
  `Get-AuditusRuntimePin.ps1`, `New-AuditusPackage.ps1`: used by the setup and its build, see "Setup program".
- `Reset-AuditusOwner.ps1 [-Reset [-ClearRecipient] [-SetupReaderSid <sid>]]` (elevated): `CogiArt.Auditus.Api.exe --reset-owner` with
  the service environment; a confirmed reset sets the rights of `setup` back to the base plus read for one account (`-SetupReaderSid`,
  else the account that runs it) and restarts the service. Then open Auditus from the Start menu: the setup opens with a new code.

- `ci\*.ps1`: steps of the CI jobs `install` and `installer` only (lay out the package, run the setup silently, check the
  installation and the setup code, take the state a re-install must keep, install again, uninstall twice, hide the .NET runtime);
  never part of a package.

Folder names, the health address and the ready marker are defined once in `AuditusInstallCommon.ps1` (`Get-AuditusLayout`,
`Get-AuditusHealthUrl`). No script that runs on the installing PC downloads anything; its only web request is the local health
check (guard test `WindowsInstallScriptsGuardTests`). The only download on the installing PC is the one of the web setup itself (the
Microsoft runtime installer, SHA-256 of the pin); guard test `WindowsSetupGuardTests`.

## First setup and the setup code

The API runs with `RequireSetupCode`: 127.0.0.1 answers every user account of the PC, so the first setup needs the one-time setup code
also here. The API writes it to `C:\ProgramData\CogiArtAuditus\setup\setup-code.txt`; `Open-Auditus.ps1` reads it and opens
`/setup#code=<code>`.

- Who may read the code: SYSTEM and Administrators, the API account (it writes and renews the file), and the user accounts that got a
  read entry: the account that ran the installation (or `-SetupReaderSid`), and every account that `Open-Auditus.ps1 -GrantSetupRead`
  added after one Windows prompt. Only SIDs of existing user accounts are accepted there (shape `S-1-5-21-...` or `S-1-12-1-...`,
  relative id at least 1000, and Windows names the SID a user, not a group).
- Running the installation again keeps only the allow entries on `setup` whose SID has the user shape (`S-1-5-21-...` or
  `S-1-12-1-...`, relative id at least 1000; Windows is not asked, so a created group of that shape would stay). Every other entry is
  dropped, deny entries and built-in groups included, and the base entries are written again. `Reset-AuditusOwner.ps1 -Reset` drops the user read entries too.
- The launcher opens nothing when another program holds port 5080: it compares every listener on the port with the process of the
  service `CogiArtAuditus` (`Get-NetTCPConnection`, `Win32_Service`, both without administrator rights) before it reads the code.
- Started elevated (UAC off, an administrator console), the launcher never starts Edge itself: it hands the address to `explorer.exe`,
  which opens it in the default browser of the user's desktop, without the app window.

Residual risks (accepted):

- The block after 6 wrong setup codes holds for 15 minutes for everybody on the PC, also with the right code, and any user of the PC
  can cause it. Wait the 15 minutes, or run `Reset-AuditusOwner.ps1 -Reset` as administrator: the restart of the service lifts the
  block (the count is kept in memory only).
- The code stays on the command line of the Edge window as long as that window runs. Other standard users cannot read another user's
  process command line; administrators can, but they can read the code file anyway.
- Between the port check and the start of the browser another program could take the port only if the service stopped in that moment.

## Not yet verified

- The interactive setup: the download page of the web flavour, the progress page while the runtime installs, the texts of the last
  page and the uninstall question are seen only in a silent CI run; whether `conhost --headless` hides every window on a real desktop.
  Both need a person at a PC (package P11).
- The `/repair` fallback of the runtime installation: no CI leg leaves a framework missing after its installer.

- The whole installation on a real Windows (only the CI job will show it): virtual accounts reaching their folders through the closed
  data folder, the event log under a virtual account, PostgreSQL under NetworkService in `C:\ProgramData\CogiArtAuditus\pgdata`, the
  first start within the start timeout of the service manager (the API migrates the database before it reports "running").
- Creating folders with the Administrators group as owner (needs elevation, never run outside CI), the role and database set-up with
  the separate superuser, initdb reading its password file from the admin folder, and a second install passing the folder checks.
- `Klacks.Stt` registers its Windows service as `KlacksStt` internally; for a service of its own process Windows ignores that name
  (expected, to be confirmed by the CI job).
