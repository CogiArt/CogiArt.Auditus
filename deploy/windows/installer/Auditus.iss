; Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
;
; Inno Setup wrapper of the Auditus installation on a Windows PC (spec 2026-12-14 sections 4, 5, 6 and 12, package P4): one
; Auditus-Setup-win-<arch>.exe (flavour web) or Auditus-Setup-Store-win-<arch>.exe (flavour store) built by New-AuditusPackage.ps1.
; All installation logic stays in the PowerShell scripts of the package (proven by the CI gate); the setup only checks the PC before it
; changes anything (through scripts of the package as well), installs the .NET runtime from Microsoft when it is missing, runs
; scripts\Install-AuditusPackage.ps1 hidden, shows its progress and finally opens Auditus through the launcher as the signed-in user.
; Modelled on Klacks.Api deploy/native/windows/installer/Klacks.iss (without the country page, the .url shortcut and the version
; comparison).
;
; Order:
;   InitializeSetup    another installed version of Auditus (current\RELEASE) -> refused with a message; updates come with P7.
;   PrepareToInstall   the setup folder is {commonpf64}\CogiArtAuditusSetup (a /DIR= elsewhere is refused); ports 5080 and 5095 free or
;                      Auditus' own (Test-AuditusSetupPorts.ps1) -> else refused, naming the program; .NET: Test-AuditusSetupRuntime.ps1
;                      checks Microsoft.AspNetCore.App and Microsoft.NETCore.App against the minimums of the bundle's RELEASE (the rule
;                      of Install-Auditus.ps1). Missing -> the pinned Microsoft installers (web: downloaded with their SHA-256; store:
;                      carried inside the setup, never downloaded) run with /install /quiet /norestart, the ASP.NET Core Runtime
;                      first, the .NET Runtime only when Microsoft.NETCore.App is still missing (the CI gate showed that the ASP.NET
;                      Core Runtime installer does not bring it); an installer that ends without its framework in place is run once
;                      more with /repair. The check script runs again after each installer; exit codes go to the setup log, 3010
;                      asks for a restart at the end. A PC with the runtime at or above the RELEASE minimum installs and downloads
;                      nothing: the pin is only the install source.
;   ssPostInstall      Install-AuditusPackage.ps1 -Unattended (64-bit Windows PowerShell 5.1: 64-bit install mode, so {sys} is the
;                      64-bit System32 for Exec and [Run]); report in {app}\reports, a folder only SYSTEM and the administrators
;                      read (created so by Install-AuditusPackage.ps1).
;   Finish             checkbox "Open Auditus" (on): the launcher Open-Auditus.ps1 as the original user, never elevated
;                      (runasoriginaluser), hidden through conhost.exe --headless. The Start menu entry "Auditus" (all users) runs the
;                      same launcher; Windows starts shortcuts without elevation. A failed installation names the report path.
;   Uninstall          Uninstall-Auditus.ps1 from {app}\scripts; the data stays unless the user agrees (question, default No) or
;                      /REMOVEDATA is given; a failed script aborts the uninstallation before Inno removes anything.
; The setup passes no -SetupReaderSid: Install-Auditus.ps1 grants the read right on the setup code to the account of the elevated
; setup. With over-the-shoulder elevation (a standard user types an administrator's password) that is the administrator; the launcher
; of the standard user then asks Windows once for the read right (Open-Auditus.ps1 -GrantSetupRead). Accepted, it needs no second
; channel to learn the original user's SID.
;
; Defines (iscc /D...): Version = x.y.z[-suffix], VersionCore = x.y.z; Arch = x64 or arm64; Flavour = web or store; SetupBaseName =
; the file name of the setup without .exe (Get-AuditusSetupBaseName); SourceDir = package folder of New-AuditusPackage.ps1; RuntimeDir
; = folder of the Microsoft runtime installers (store); OutputDir; InstalledSizeBytes; RuntimeVersion, AspNetCoreFile, AspNetCoreUrl,
; AspNetCoreSha256, NetCoreFile, NetCoreUrl, NetCoreSha256 = the pin of runtime.json (their shapes are checked below as well); Sign =
; sign setup and uninstaller (needs /Ssigntool=<command>; package P6, never in the CI gate). Needs Inno Setup 6.4 or newer.
; The names shared with the PowerShell scripts (folders, markers, exit codes of the checks, framework names) are the values of
; AuditusInstallCommon.ps1; the guard test WindowsSetupGuardTests compares them.
;
; Silent use:  Auditus-Setup-win-x64.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=setup.log   (never opens a browser)
;              unins000.exe /VERYSILENT /SUPPRESSMSGBOXES [/REMOVEDATA]                          (keeps the data without /REMOVEDATA)
; Exit codes of the setup: 0 = Auditus installed and answering; 1 = refused at the start (another installed version, wrong processor:
; the x64 setup refuses ARM64 Windows, the arm64 setup any other) or the installation script failed (report in {app}\reports);
; 2 = cancelled; 7 = refused before any change (another setup folder, a port held by another program, the .NET runtime could not be
; downloaded or installed); other values are Inno Setup's own. Uninstaller: 0 = removed, non-zero = not removed (Auditus stays listed,
; see the uninstall report in {app}\reports).

#if Ver < EncodeVer(6, 4, 0)
  #error Auditus needs Inno Setup 6.4 or newer (protected temporary folder).
#endif
#ifndef Version
  #error Pass /DVersion=x.y.z
#endif
#ifndef VersionCore
  #define VersionCore Version
#endif
#ifndef Arch
  #error Pass /DArch=x64 or /DArch=arm64
#endif
#if Arch == "x64"
  #define ArchAllowed "x64os"
#elif Arch == "arm64"
  #define ArchAllowed "arm64"
#else
  #error Pass /DArch=x64 or /DArch=arm64
#endif
#ifndef SetupBaseName
  #error Pass /DSetupBaseName=<file name of the setup without .exe>
#endif
#ifndef Flavour
  #error Pass /DFlavour=web or /DFlavour=store
#endif
#if Flavour == "store"
  #ifndef RuntimeDir
    #error Pass /DRuntimeDir=<folder of the Microsoft runtime installers>
  #endif
#elif Flavour != "web"
  #error Pass /DFlavour=web or /DFlavour=store
#endif
#ifndef SourceDir
  #error Pass /DSourceDir=<package folder of New-AuditusPackage.ps1>
#endif
#ifndef OutputDir
  #define OutputDir "."
#endif
#ifndef InstalledSizeBytes
  #error Pass /DInstalledSizeBytes=<bytes of the unpacked program, measured by New-AuditusPackage.ps1>
#endif
#if !Defined(RuntimeVersion) || !Defined(AspNetCoreFile) || !Defined(AspNetCoreUrl) || !Defined(AspNetCoreSha256) || !Defined(NetCoreFile) || !Defined(NetCoreUrl) || !Defined(NetCoreSha256)
  #error Pass the runtime pin (/DRuntimeVersion, /DAspNetCoreFile, /DAspNetCoreUrl, /DAspNetCoreSha256, /DNetCoreFile, /DNetCoreUrl, /DNetCoreSha256)
#endif

; Shape checks of the pin (New-AuditusPackage.ps1 checks them as well): the values end up in Pascal strings and command lines.
#define CheckBad 0
#define CheckValue ""
#define CheckAllowed ""
#define CheckIndex 0
#sub CheckOneCharacter
  #if Pos(Copy(CheckValue, CheckIndex, 1), CheckAllowed) == 0
    #expr CheckBad = 1
  #endif
#endsub
#sub CheckCharacters
  #expr CheckBad = (Len(CheckValue) == 0 ? 1 : 0)
  #for {CheckIndex = 1; CheckIndex <= Len(CheckValue); CheckIndex++} CheckOneCharacter
#endsub
#define DigitCharacters "0123456789"
#define HexCharacters DigitCharacters + "abcdef"
#define FileNameCharacters DigitCharacters + "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz._-"
#define UrlCharacters FileNameCharacters + ":/"
#define PinDownloadHost "https://builds.dotnet.microsoft.com/"
#define Sha256Length 64
#expr CheckValue = RuntimeVersion, CheckAllowed = DigitCharacters + "."
#expr CheckCharacters
#if CheckBad || Pos("..", RuntimeVersion) > 0 || Copy(RuntimeVersion, 1, 1) == "." || Copy(RuntimeVersion, Len(RuntimeVersion), 1) == "." || Len(RuntimeVersion) - Len(StringChange(RuntimeVersion, ".", "")) != 2
  #error RuntimeVersion must have the form x.y.z
#endif
#expr CheckValue = AspNetCoreFile, CheckAllowed = FileNameCharacters
#expr CheckCharacters
#if CheckBad
  #error AspNetCoreFile may only hold letters, digits, dot, underscore and hyphen
#endif
#expr CheckValue = NetCoreFile, CheckAllowed = FileNameCharacters
#expr CheckCharacters
#if CheckBad
  #error NetCoreFile may only hold letters, digits, dot, underscore and hyphen
#endif
#expr CheckValue = AspNetCoreSha256, CheckAllowed = HexCharacters
#expr CheckCharacters
#if CheckBad || Len(AspNetCoreSha256) != Sha256Length
  #error AspNetCoreSha256 must be 64 lowercase hexadecimal digits
#endif
#expr CheckValue = NetCoreSha256, CheckAllowed = HexCharacters
#expr CheckCharacters
#if CheckBad || Len(NetCoreSha256) != Sha256Length
  #error NetCoreSha256 must be 64 lowercase hexadecimal digits
#endif
#expr CheckValue = AspNetCoreUrl, CheckAllowed = UrlCharacters
#expr CheckCharacters
#if CheckBad || Pos(PinDownloadHost, AspNetCoreUrl) != 1
  #error AspNetCoreUrl must be an address on builds.dotnet.microsoft.com
#endif
#expr CheckValue = NetCoreUrl, CheckAllowed = UrlCharacters
#expr CheckCharacters
#if CheckBad || Pos(PinDownloadHost, NetCoreUrl) != 1
  #error NetCoreUrl must be an address on builds.dotnet.microsoft.com
#endif

#define SetupFolder "{commonpf64}\CogiArtAuditusSetup"
#define ProgramRoot "{commonpf64}\CogiArtAuditus"
#define ScriptsFolder "scripts"
#define BundleFolder "bundle"
#define ReleaseFile "RELEASE"
#define CurrentLink "current"
#define LauncherScript "Open-Auditus.ps1"
#define ReportsFolder "reports"
#define PowerShellExe "{sys}\WindowsPowerShell\v1.0\powershell.exe"
#define LauncherParameters '--headless ""' + PowerShellExe + '"" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""' + ProgramRoot + '\' + ScriptsFolder + '\' + LauncherScript + '""'
#define HealthWaitSeconds "600"
#define ReadyMarker "READY"
#define CompletedMarker "COMPLETED"
#define FailedMarker "FAILED"
#define IconFileName "auditus.ico"
#define ReportTimestampFormat "yyyymmdd-hhnnss"
#define InstallReportPrefix "Auditus-Installation-Report-"
#define UninstallReportPrefix "Auditus-Uninstall-Report-"
#define PortCheckScript "Test-AuditusSetupPorts.ps1"
#define RuntimeCheckScript "Test-AuditusSetupRuntime.ps1"
#define CommonScript "AuditusInstallCommon.ps1"

[Setup]
AppId={{78535666-E706-45C4-95E1-36C9A86BB505}
AppName=Auditus
AppVersion={#Version}
AppPublisher=Heribert Gasparoli
VersionInfoVersion={#VersionCore}
DefaultDirName={#SetupFolder}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed={#ArchAllowed}
ArchitecturesInstallIn64BitMode={#ArchAllowed}
MinVersion=10.0.17763
#ifdef Sign
SignTool=signtool
SignedUninstaller=yes
#endif
OutputDir={#OutputDir}
OutputBaseFilename={#SetupBaseName}
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
UninstallDisplayName=Auditus
UninstallDisplayIcon={app}\{#IconFileName}
SetupIconFile={#IconFileName}
UninstallDisplaySize={#InstalledSizeBytes}
SetupLogging=yes
CloseApplications=no
RestartApplications=no
LanguageDetectionMethod=uilanguage

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"

[CustomMessages]
english.InstallingStep=Setting up Auditus. This can take a few minutes...
english.RuntimeTitle=Installing .NET from Microsoft
english.RuntimeDescription=Auditus needs the .NET Runtime and the ASP.NET Core Runtime %1 from Microsoft.
english.RuntimeDownloadFailed=The .NET runtime could not be downloaded from Microsoft:%n%1%n%nPlease check the internet connection and run the setup again. Auditus was not installed.
english.RuntimeFailed=The .NET runtime from Microsoft could not be installed (%1). Auditus was not installed. Please restart the computer and run the setup again.
english.RuntimeRestart=Windows asks for a restart to finish the installation of .NET. Auditus is already running.
english.PortInUse=Port %1 is used by the program %2 (process %3). Auditus needs this port. Close that program or change its settings, then run the setup again. Nothing was changed.
english.PortReserved=Port %1 cannot be used on this computer; Windows may reserve it (for example for Hyper-V or WSL). Nothing was changed.
english.CheckFailed=The setup could not check this computer (%1). Nothing was changed.
english.WrongFolder=This setup installs only into %1. Run it without /DIR. Nothing was changed.
english.OtherVersionInstalled=Auditus %1 is installed on this computer; this setup contains version %2. An installed version of Auditus cannot be replaced yet.%n%nUninstall Auditus in the Windows settings (Apps > Installed apps) and keep its data. Then run this setup again: it takes the data over.
english.OpenAuditus=Open Auditus
english.FinishReady=Auditus is installed and running. When it opens for the first time, you set the owner password. Later you open Auditus from the Start menu ("Auditus").
english.FinishFailed=The installation did not finish. The installation report (administrators only) is here:
english.AskRemoveData=Also delete the data of Auditus (database with notes and accounts, keys, settings, speech models and backups)?%n%nChoose No to keep the data for a later installation.
english.UninstallFailed=Auditus could not be removed completely. It stays in the list of installed apps, so you can start the uninstallation from there again.%n%nPlease restart the computer and then start the uninstallation again.
english.UninstallFailedReport=The uninstallation report is here:
english.UninstallFailedNoReport=No uninstallation report was written.
german.InstallingStep=Auditus wird eingerichtet. Das kann einige Minuten dauern...
german.RuntimeTitle=.NET von Microsoft wird installiert
german.RuntimeDescription=Auditus braucht die .NET Runtime und die ASP.NET Core Runtime %1 von Microsoft.
german.RuntimeDownloadFailed=Die .NET-Laufzeit konnte nicht von Microsoft geladen werden:%n%1%n%nBitte prüfe die Internetverbindung und starte das Setup erneut. Auditus wurde nicht installiert.
german.RuntimeFailed=Die .NET-Laufzeit von Microsoft konnte nicht installiert werden (%1). Auditus wurde nicht installiert. Bitte starte den Computer neu und starte das Setup erneut.
german.RuntimeRestart=Windows möchte neu starten, um die Installation von .NET abzuschliessen. Auditus läuft bereits.
german.PortInUse=Port %1 wird vom Programm %2 (Prozess %3) verwendet. Auditus braucht diesen Port. Beende dieses Programm oder ändere seine Einstellungen und starte das Setup danach erneut. Es wurde nichts verändert.
german.PortReserved=Port %1 kann auf diesem Computer nicht verwendet werden; Windows reserviert ihn möglicherweise (zum Beispiel für Hyper-V oder WSL). Es wurde nichts verändert.
german.CheckFailed=Das Setup konnte diesen Computer nicht prüfen (%1). Es wurde nichts verändert.
german.WrongFolder=Dieses Setup installiert nur nach %1. Starte es ohne /DIR. Es wurde nichts verändert.
german.OtherVersionInstalled=Auf diesem Computer ist Auditus %1 installiert; dieses Setup enthält die Version %2. Eine installierte Version von Auditus kann noch nicht ersetzt werden.%n%nDeinstalliere Auditus in den Windows-Einstellungen (Apps > Installierte Apps) und behalte dabei die Daten. Starte danach dieses Setup erneut: Es übernimmt die Daten.
german.OpenAuditus=Auditus öffnen
german.FinishReady=Auditus ist installiert und läuft. Beim ersten Öffnen legst du das Passwort des Owners fest. Später öffnest du Auditus über das Startmenü ("Auditus").
german.FinishFailed=Die Installation wurde nicht abgeschlossen. Der Installationsbericht (nur für Administratoren) liegt hier:
german.AskRemoveData=Sollen auch die Daten von Auditus gelöscht werden (Datenbank mit Notizen und Konten, Schlüssel, Einstellungen, Sprachmodelle und Sicherungen)?%n%nMit Nein bleiben die Daten für eine spätere Installation erhalten.
german.UninstallFailed=Auditus konnte nicht vollständig entfernt werden. Auditus bleibt in der Liste der installierten Apps, damit du die Deinstallation dort erneut starten kannst.%n%nBitte starte den Computer neu und starte die Deinstallation danach noch einmal.
german.UninstallFailedReport=Der Deinstallationsbericht liegt hier:
german.UninstallFailedNoReport=Es wurde kein Deinstallationsbericht geschrieben.
french.InstallingStep=Auditus est en cours de configuration. Cela peut prendre quelques minutes...
french.RuntimeTitle=Installation de .NET de Microsoft
french.RuntimeDescription=Auditus a besoin du .NET Runtime et de l'ASP.NET Core Runtime %1 de Microsoft.
french.RuntimeDownloadFailed=Le runtime .NET n'a pas pu être téléchargé depuis Microsoft :%n%1%n%nVeuillez vérifier la connexion Internet et relancer l'installation. Auditus n'a pas été installé.
french.RuntimeFailed=Le runtime .NET de Microsoft n'a pas pu être installé (%1). Auditus n'a pas été installé. Veuillez redémarrer l'ordinateur et relancer l'installation.
french.RuntimeRestart=Windows demande un redémarrage pour terminer l'installation de .NET. Auditus fonctionne déjà.
french.PortInUse=Le port %1 est utilisé par le programme %2 (processus %3). Auditus a besoin de ce port. Fermez ce programme ou modifiez ses paramètres, puis relancez l'installation. Rien n'a été modifié.
french.PortReserved=Le port %1 ne peut pas être utilisé sur cet ordinateur ; Windows le réserve peut-être (par exemple pour Hyper-V ou WSL). Rien n'a été modifié.
french.CheckFailed=L'installation n'a pas pu vérifier cet ordinateur (%1). Rien n'a été modifié.
french.WrongFolder=Cette installation s'installe uniquement dans %1. Lancez-la sans /DIR. Rien n'a été modifié.
french.OtherVersionInstalled=Auditus %1 est installé sur cet ordinateur ; cette installation contient la version %2. Une version installée de Auditus ne peut pas encore être remplacée.%n%nDésinstallez Auditus dans les paramètres de Windows (Applications > Applications installées) en conservant les données. Relancez ensuite cette installation : elle reprend les données.
french.OpenAuditus=Ouvrir Auditus
french.FinishReady=Auditus est installé et fonctionne. À la première ouverture, vous définissez le mot de passe du propriétaire. Ensuite, vous ouvrez Auditus depuis le menu Démarrer (« Auditus »).
french.FinishFailed=L'installation ne s'est pas terminée. Le rapport d'installation (administrateurs uniquement) se trouve ici :
french.AskRemoveData=Supprimer aussi les données de Auditus (base de données avec notes et comptes, clés, paramètres, modèles vocaux et sauvegardes) ?%n%nChoisissez Non pour conserver les données pour une installation ultérieure.
french.UninstallFailed=Auditus n'a pas pu être entièrement supprimé. Il reste dans la liste des applications installées, afin que vous puissiez relancer la désinstallation depuis celle-ci.%n%nVeuillez redémarrer l'ordinateur, puis relancer la désinstallation.
french.UninstallFailedReport=Le rapport de désinstallation se trouve ici :
french.UninstallFailedNoReport=Aucun rapport de désinstallation n'a été écrit.
italian.InstallingStep=Configurazione di Auditus in corso. Può richiedere alcuni minuti...
italian.RuntimeTitle=Installazione di .NET di Microsoft
italian.RuntimeDescription=Auditus richiede .NET Runtime e ASP.NET Core Runtime %1 di Microsoft.
italian.RuntimeDownloadFailed=Non è stato possibile scaricare il runtime .NET da Microsoft:%n%1%n%nVerificare la connessione a Internet e avviare di nuovo l'installazione. Auditus non è stato installato.
italian.RuntimeFailed=Non è stato possibile installare il runtime .NET di Microsoft (%1). Auditus non è stato installato. Riavviare il computer e avviare di nuovo l'installazione.
italian.RuntimeRestart=Windows chiede un riavvio per completare l'installazione di .NET. Auditus è già in funzione.
italian.PortInUse=La porta %1 è usata dal programma %2 (processo %3). Auditus ha bisogno di questa porta. Chiudere quel programma o modificarne le impostazioni, poi avviare di nuovo l'installazione. Non è stato modificato nulla.
italian.PortReserved=La porta %1 non può essere usata su questo computer; Windows potrebbe riservarla (ad esempio per Hyper-V o WSL). Non è stato modificato nulla.
italian.CheckFailed=L'installazione non ha potuto verificare questo computer (%1). Non è stato modificato nulla.
italian.WrongFolder=Questa installazione installa solo in %1. Avviarla senza /DIR. Non è stato modificato nulla.
italian.OtherVersionInstalled=Su questo computer è installato Auditus %1; questa installazione contiene la versione %2. Una versione installata di Auditus non può ancora essere sostituita.%n%nDisinstallare Auditus nelle impostazioni di Windows (App > App installate) conservando i dati. Poi avviare di nuovo questa installazione: riprende i dati.
italian.OpenAuditus=Apri Auditus
italian.FinishReady=Auditus è installato e in funzione. Alla prima apertura si imposta la password del proprietario. In seguito si apre Auditus dal menu Start ("Auditus").
italian.FinishFailed=L'installazione non è stata completata. Il rapporto di installazione (solo amministratori) si trova qui:
italian.AskRemoveData=Eliminare anche i dati di Auditus (database con note e account, chiavi, impostazioni, modelli vocali e backup)?%n%nScegliere No per conservare i dati per un'installazione successiva.
italian.UninstallFailed=Non è stato possibile rimuovere completamente Auditus. Rimane nell'elenco delle app installate, così da poter avviare di nuovo la disinstallazione da lì.%n%nRiavviare il computer e poi avviare di nuovo la disinstallazione.
italian.UninstallFailedReport=Il rapporto di disinstallazione si trova qui:
italian.UninstallFailedNoReport=Non è stato scritto alcun rapporto di disinstallazione.


[Files]
Source: "{#SourceDir}\*"; DestDir: "{tmp}\package"; Flags: ignoreversion recursesubdirs createallsubdirs deleteafterinstall
Source: "{#SourceDir}\{#ScriptsFolder}\Uninstall-Auditus.ps1"; DestDir: "{app}\{#ScriptsFolder}"; Flags: ignoreversion
Source: "{#SourceDir}\{#ScriptsFolder}\{#CommonScript}"; DestDir: "{app}\{#ScriptsFolder}"; Flags: ignoreversion
Source: "{#SourceDir}\{#ScriptsFolder}\{#PortCheckScript}"; Flags: dontcopy
Source: "{#SourceDir}\{#ScriptsFolder}\{#RuntimeCheckScript}"; Flags: dontcopy
Source: "{#SourceDir}\{#ScriptsFolder}\{#CommonScript}"; Flags: dontcopy
Source: "{#SourceDir}\{#BundleFolder}\{#ReleaseFile}"; Flags: dontcopy
Source: "{#IconFileName}"; DestDir: "{app}"; Flags: ignoreversion
#if Flavour == "store"
Source: "{#RuntimeDir}\{#AspNetCoreFile}"; Flags: dontcopy noencryption
Source: "{#RuntimeDir}\{#NetCoreFile}"; Flags: dontcopy noencryption
#endif

[Icons]
Name: "{autoprograms}\Auditus"; Filename: "{sys}\conhost.exe"; Parameters: "{#LauncherParameters}"; WorkingDir: "{#ProgramRoot}\{#ScriptsFolder}"; IconFilename: "{app}\{#IconFileName}"

[UninstallDelete]
Type: files; Name: "{app}\{#ReportsFolder}\{#InstallReportPrefix}*.txt"
Type: files; Name: "{app}\{#ReportsFolder}\{#UninstallReportPrefix}*.txt"
Type: dirifempty; Name: "{app}\{#ReportsFolder}"

[Run]
Filename: "{sys}\conhost.exe"; Parameters: "{#LauncherParameters}"; Description: "{cm:OpenAuditus}"; Flags: postinstall runasoriginaluser nowait skipifsilent; Check: InstallSucceeded

[Code]
const
  PollMilliseconds = 500;
  ExitCodeInstallFailed = 1;
  { The exit codes of the check scripts ($AuditusCheckPassed, ...Found, ...Failed, ...ReservedPort of AuditusInstallCommon.ps1). }
  CheckPassed = 0;
  CheckFound = 1;
  CheckFailedCode = 2;
  CheckReservedPort = 3;
  RebootRequiredExitCode = 3010;
  NotStartedExitCode = -1;
  { $AuditusAspNetCoreFramework and $AuditusNetCoreFramework of AuditusInstallCommon.ps1. }
  AspNetCoreFramework = 'Microsoft.AspNetCore.App';
  NetCoreFramework = 'Microsoft.NETCore.App';
  ReleaseVersionPrefix = 'version ';
  FieldSeparator = '|';
  Sha256Length = {#Sha256Length};

function SetTimer(Window: LongWord; EventId: LongWord; Elapse: LongWord; TimerProc: LongWord): LongWord;
  external 'SetTimer@user32.dll stdcall';
function KillTimer(Window: LongWord; EventId: LongWord): Boolean;
  external 'KillTimer@user32.dll stdcall';

var
  Failed: Boolean;
  RuntimeRestartNeeded: Boolean;
  ReportFile: String;
  InstallStatusFile: String;
  RuntimePage: TOutputProgressWizardPage;
#if Flavour == "web"
  DownloadPage: TDownloadWizardPage;
#endif

function PowerShellExe: String;
begin
  Result := ExpandConstant('{#PowerShellExe}');
end;

function ParamPresent(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/' + Name) = 0 then
      Result := True;
end;

{ The text before the first separator; Line keeps the rest (empty when there is no separator). Never assign the result to the
  variable passed as Line: Pascal Script then keeps the rest, not the result. }
function NextField(var Line: String; const Separator: String): String;
var
  P: Integer;
begin
  P := Pos(Separator, Line);
  if P = 0 then
  begin
    Result := Line;
    Line := '';
  end
  else
  begin
    Result := Copy(Line, 1, P - 1);
    Line := Copy(Line, P + Length(Separator), Length(Line));
  end;
end;

function FirstLine(const Lines: TArrayOfString): String;
begin
  Result := '';
  if GetArrayLength(Lines) > 0 then
    Result := Lines[0];
end;

function PresenceText(Present: Boolean): String;
begin
  if Present then
    Result := 'present'
  else
    Result := 'missing';
end;

{ The version of the installed Auditus (line "version x.y.z" of current\RELEASE), or '' when none is installed. }
function InstalledVersion: String;
var
  Lines: TArrayOfString;
  I: Integer;
begin
  Result := '';
  if LoadStringsFromFile(ExpandConstant('{#ProgramRoot}\{#CurrentLink}\{#ReleaseFile}'), Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do
      if Copy(Lines[I], 1, Length(ReleaseVersionPrefix)) = ReleaseVersionPrefix then
        Result := Trim(Copy(Lines[I], Length(ReleaseVersionPrefix) + 1, Length(Lines[I])));
end;

{ Another installed version is refused (Install-Auditus.ps1 refuses it as well); the same version may be installed again. }
function InitializeSetup: Boolean;
var
  Installed: String;
begin
  Result := True;
  Installed := InstalledVersion;
  Log('Installed Auditus version: "' + Installed + '", this setup: {#Version}');
  if (Installed <> '') and (Installed <> '{#Version}') then
  begin
    SuppressibleMsgBox(FmtMessage(CustomMessage('OtherVersionInstalled'), [Installed, '{#Version}']), mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

procedure InitializeWizard;
begin
  RuntimePage := CreateOutputProgressPage(CustomMessage('RuntimeTitle'), FmtMessage(CustomMessage('RuntimeDescription'), ['{#RuntimeVersion}']));
#if Flavour == "web"
  DownloadPage := CreateDownloadPage(CustomMessage('RuntimeTitle'), FmtMessage(CustomMessage('RuntimeDescription'), ['{#RuntimeVersion}']), nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
#endif
end;

{ Puts the check scripts and the bundle's RELEASE into the temporary folder (before the package itself is copied). }
procedure ExtractCheckFiles;
begin
  ExtractTemporaryFile('{#CommonScript}');
  ExtractTemporaryFile('{#PortCheckScript}');
  ExtractTemporaryFile('{#RuntimeCheckScript}');
  ExtractTemporaryFile('{#ReleaseFile}');
end;

{ Runs one check script of the package hidden with -ResultPath; True when it ran. Code is its exit code, Lines its result file. }
function RunCheck(const Script, Arguments, ResultName: String; var Code: Integer; var Lines: TArrayOfString): Boolean;
var
  ResultFile: String;
begin
  ResultFile := ExpandConstant('{tmp}\') + ResultName;
  DeleteFile(ResultFile);
  SetArrayLength(Lines, 0);
  Result := Exec(PowerShellExe, '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\') + Script + '" -ResultPath "' +
    ResultFile + '"' + Arguments, ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, Code);
  if Result then
    LoadStringsFromFile(ResultFile, Lines)
  else
    Log(Script + ' could not be started: ' + SysErrorMessage(Code));
end;

function CheckFailedText(Started: Boolean; Code: Integer; const Lines: TArrayOfString): String;
var
  Reason: String;
begin
  if not Started then
    Reason := SysErrorMessage(Code)
  else
  begin
    Reason := FirstLine(Lines);
    if Reason = '' then
      Reason := 'exit code ' + IntToStr(Code);
  end;
  Result := FmtMessage(CustomMessage('CheckFailed'), [Reason]);
end;

{ '' when ports 5080 and 5095 can be used, else the message naming the program or the reservation. The kind is the exit code of
  Test-AuditusSetupPorts.ps1; its first line holds the port (and the process). }
function CheckPorts: String;
var
  Lines: TArrayOfString;
  Code: Integer;
  Started: Boolean;
  Line, Port, ProcessId: String;
begin
  Result := '';
  Started := RunCheck('{#PortCheckScript}', '', 'auditus-port-check.txt', Code, Lines);
  Line := FirstLine(Lines);
  Log('Port check: exit code ' + IntToStr(Code) + ', "' + Line + '"');
  if Started and (Code = CheckPassed) then
    Exit;
  if Started and (Code = CheckFound) then
  begin
    NextField(Line, FieldSeparator);
    Port := NextField(Line, FieldSeparator);
    ProcessId := NextField(Line, FieldSeparator);
    Result := FmtMessage(CustomMessage('PortInUse'), [Port, Line, ProcessId]);
  end
  else if Started and (Code = CheckReservedPort) then
  begin
    NextField(Line, FieldSeparator);
    Port := NextField(Line, FieldSeparator);
    Result := FmtMessage(CustomMessage('PortReserved'), [Port]);
  end
  else
    Result := CheckFailedText(Started, Code, Lines);
end;

{ Runs Test-AuditusSetupRuntime.ps1 against the minimums of the bundle's RELEASE; '' with the missing frameworks set, else the
  message of a failed check. }
function CheckRuntime(var AspNetCoreMissing, NetCoreMissing: Boolean): String;
var
  Lines: TArrayOfString;
  Code, I: Integer;
  Started: Boolean;
  Line, Name: String;
begin
  Result := '';
  AspNetCoreMissing := False;
  NetCoreMissing := False;
  Started := RunCheck('{#RuntimeCheckScript}', ' -ReleasePath "' + ExpandConstant('{tmp}\{#ReleaseFile}') + '"',
    'auditus-runtime-check.txt', Code, Lines);
  if not Started or ((Code <> CheckPassed) and (Code <> CheckFound)) then
  begin
    Result := CheckFailedText(Started, Code, Lines);
    Log('Runtime check failed: ' + Result);
    Exit;
  end;
  for I := 1 to GetArrayLength(Lines) - 1 do
  begin
    Line := Lines[I];
    Name := NextField(Line, FieldSeparator);
    if Name = AspNetCoreFramework then
      AspNetCoreMissing := True
    else if Name = NetCoreFramework then
      NetCoreMissing := True;
  end;
  Log('Runtime check in ' + FirstLine(Lines) + ' against the minimums of RELEASE: ' + AspNetCoreFramework + ' ' +
    PresenceText(not AspNetCoreMissing) + ', ' + NetCoreFramework + ' ' + PresenceText(not NetCoreMissing));
end;

{ True when the check runs and finds the framework at or above its RELEASE minimum. }
function FrameworkPresent(const Framework: String): Boolean;
var
  AspNetCoreMissing, NetCoreMissing: Boolean;
begin
  Result := False;
  if CheckRuntime(AspNetCoreMissing, NetCoreMissing) <> '' then
    Exit;
  if Framework = AspNetCoreFramework then
    Result := not AspNetCoreMissing
  else
    Result := not NetCoreMissing;
end;

#if Flavour == "web"
{ Web flavour: downloads the needed installers of the pin into the temporary folder; DownloadTemporaryFile checks their SHA-256 and
  raises on any difference (an empty SHA-256 would switch that check off, so a pin without one is refused). '' on success, else the
  message. }
function FetchRuntimeInstallers(AspNetCore, NetCore: Boolean): String;
begin
  Result := '';
  if (Length('{#AspNetCoreSha256}') <> Sha256Length) or (Length('{#NetCoreSha256}') <> Sha256Length) then
  begin
    Result := FmtMessage(CustomMessage('RuntimeDownloadFailed'), ['no SHA-256 in the runtime pin']);
    Exit;
  end;
  try
    if WizardSilent then
    begin
      if AspNetCore then
        DownloadTemporaryFile('{#AspNetCoreUrl}', '{#AspNetCoreFile}', '{#AspNetCoreSha256}', nil);
      if NetCore then
        DownloadTemporaryFile('{#NetCoreUrl}', '{#NetCoreFile}', '{#NetCoreSha256}', nil);
    end
    else
    begin
      DownloadPage.Clear;
      if AspNetCore then
        DownloadPage.Add('{#AspNetCoreUrl}', '{#AspNetCoreFile}', '{#AspNetCoreSha256}');
      if NetCore then
        DownloadPage.Add('{#NetCoreUrl}', '{#NetCoreFile}', '{#NetCoreSha256}');
      DownloadPage.Show;
      try
        DownloadPage.Download;
      finally
        DownloadPage.Hide;
      end;
    end;
  except
    Log('Runtime download failed: ' + GetExceptionMessage);
    Result := FmtMessage(CustomMessage('RuntimeDownloadFailed'), [GetExceptionMessage]);
  end;
end;
#else
{ Store flavour: the unchanged Microsoft installers travel inside the setup; nothing is downloaded. }
function FetchRuntimeInstallers(AspNetCore, NetCore: Boolean): String;
begin
  Result := '';
  if AspNetCore then
    ExtractTemporaryFile('{#AspNetCoreFile}');
  if NetCore then
    ExtractTemporaryFile('{#NetCoreFile}');
end;
#endif

{ Runs one Microsoft installer quietly (Mode install or repair); its exit code, NotStartedExitCode when it could not be started. }
function RunRuntimeInstaller(const FileName, Mode: String): Integer;
var
  Code: Integer;
begin
  if not Exec(ExpandConstant('{tmp}\') + FileName, '/' + Mode + ' /quiet /norestart', ExpandConstant('{tmp}'), SW_HIDE,
    ewWaitUntilTerminated, Code) then
  begin
    Log(FileName + ' could not be started: ' + SysErrorMessage(Code));
    Result := NotStartedExitCode;
    Exit;
  end;
  Log(FileName + ' /' + Mode + ' exited with ' + IntToStr(Code));
  if Code = RebootRequiredExitCode then
    RuntimeRestartNeeded := True;
  Result := Code;
end;

{ Installs one framework; a run that ends without the framework in place (e.g. Windows still lists that version as installed while
  its folder is gone) is followed by one /repair. True when the framework is present afterwards. }
function InstallFramework(const Framework, FileName: String; var Details: String): Boolean;
var
  Code: Integer;
begin
  Code := RunRuntimeInstaller(FileName, 'install');
  Details := Details + ' ' + FileName + ' install=' + IntToStr(Code);
  Result := FrameworkPresent(Framework);
  if (not Result) and (Code <> NotStartedExitCode) then
  begin
    Log(Framework + ' is still missing after ' + FileName + '; running it with /repair.');
    Code := RunRuntimeInstaller(FileName, 'repair');
    Details := Details + ' repair=' + IntToStr(Code);
    Result := FrameworkPresent(Framework);
  end;
  Log(Framework + ' after ' + FileName + ': ' + PresenceText(Result));
end;

{ '' when both frameworks are present (before or after installing them), else the message. }
function EnsureRuntime: String;
var
  AspNetCoreMissing, NetCoreMissing: Boolean;
  Details: String;
begin
  Result := CheckRuntime(AspNetCoreMissing, NetCoreMissing);
  if (Result <> '') or not (AspNetCoreMissing or NetCoreMissing) then
    Exit;
  Result := FetchRuntimeInstallers(AspNetCoreMissing, NetCoreMissing);
  if Result <> '' then
    Exit;
  if not WizardSilent then
  begin
    RuntimePage.SetText(CustomMessage('RuntimeTitle'), '');
    RuntimePage.ProgressBar.Style := npbstMarquee;
    RuntimePage.Show;
  end;
  try
    Details := '';
    if AspNetCoreMissing then
    begin
      if not InstallFramework(AspNetCoreFramework, '{#AspNetCoreFile}', Details) then
      begin
        Result := FmtMessage(CustomMessage('RuntimeFailed'), [Trim(Details)]);
        Exit;
      end;
      if NetCoreMissing then
      begin
        NetCoreMissing := not FrameworkPresent(NetCoreFramework);
        if NetCoreMissing then
          Log('Finding: the ASP.NET Core Runtime installer did not bring ' + NetCoreFramework + '.')
        else
          Log('Finding: the ASP.NET Core Runtime installer brought ' + NetCoreFramework + ' as well.');
      end;
    end;
    if NetCoreMissing then
    begin
      if not FileExists(ExpandConstant('{tmp}\{#NetCoreFile}')) then
      begin
        Result := FetchRuntimeInstallers(False, True);
        if Result <> '' then
          Exit;
      end;
      if not InstallFramework(NetCoreFramework, '{#NetCoreFile}', Details) then
      begin
        Result := FmtMessage(CustomMessage('RuntimeFailed'), [Trim(Details)]);
        Exit;
      end;
    end;
    Result := CheckRuntime(AspNetCoreMissing, NetCoreMissing);
    if (Result = '') and (AspNetCoreMissing or NetCoreMissing) then
      Result := FmtMessage(CustomMessage('RuntimeFailed'), [Trim(Details)]);
  finally
    if not WizardSilent then
      RuntimePage.Hide;
  end;
end;

{ Before any change: the setup folder (a /DIR= elsewhere is refused: the uninstaller and the reports belong there), the ports, then
  the .NET runtime. A non-empty answer stops the setup (exit code 7) with that message. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if CompareText(ExpandConstant('{app}'), ExpandConstant('{#SetupFolder}')) <> 0 then
    Result := FmtMessage(CustomMessage('WrongFolder'), [ExpandConstant('{#SetupFolder}')]);
  if Result = '' then
  begin
    ExtractCheckFiles;
    Result := CheckPorts;
  end;
  if Result = '' then
    Result := EnsureRuntime;
  if Result <> '' then
    Log('Setup stopped before any change: ' + Result);
end;

function NeedRestart: Boolean;
begin
  Result := RuntimeRestartNeeded;
end;

function InstallSucceeded: Boolean;
begin
  Result := not Failed;
end;

function ReadLastStatusLine(const StatusFile: String): String;
var
  Lines: TArrayOfString;
begin
  Result := '';
  try
    if LoadStringsFromFile(StatusFile, Lines) and (GetArrayLength(Lines) > 0) then
      Result := Lines[GetArrayLength(Lines) - 1];
  except
  end;
end;

procedure PollStatus(Window, Message, EventId, Time: LongWord);
var
  Line: String;
begin
  Line := ReadLastStatusLine(InstallStatusFile);
  if (Line <> '') and (Line <> '{#ReadyMarker}') and (Line <> '{#CompletedMarker}') and (Line <> '{#FailedMarker}') then
    WizardForm.FilenameLabel.Caption := Line;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Arguments, LastLine: String;
  ResultCode: Integer;
  TimerId: LongWord;
begin
  if CurStep <> ssPostInstall then
    Exit;

  InstallStatusFile := ExpandConstant('{tmp}\auditus-install-status.txt');
  DeleteFile(InstallStatusFile);
  ReportFile := ExpandConstant('{app}\{#ReportsFolder}\{#InstallReportPrefix}') + GetDateTimeString('{#ReportTimestampFormat}', #0, #0) + '.txt';
  Arguments := '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\package\{#ScriptsFolder}\Install-AuditusPackage.ps1') + '"' +
    ' -Unattended -ReportPath "' + ReportFile + '" -StatusFile "' + InstallStatusFile + '"' +
    ' -HealthTimeoutSeconds {#HealthWaitSeconds}';

  Log('Install script arguments: ' + Arguments);
  WizardForm.StatusLabel.Caption := CustomMessage('InstallingStep');
  WizardForm.ProgressGauge.Style := npbstMarquee;
  TimerId := SetTimer(0, 0, PollMilliseconds, CreateCallback(@PollStatus));
  try
    Failed := not Exec(PowerShellExe, Arguments, ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0);
  finally
    KillTimer(0, TimerId);
    WizardForm.ProgressGauge.Style := npbstNormal;
  end;

  LastLine := ReadLastStatusLine(InstallStatusFile);
  Log('Install script: exit code ' + IntToStr(ResultCode) + ', last status line "' + LastLine + '", report ' + ReportFile);
  if LastLine = '{#FailedMarker}' then
    Failed := True;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID <> wpFinished then
    Exit;
  if Failed then
    WizardForm.FinishedLabel.Caption := CustomMessage('FinishFailed') + #13#10 + ReportFile
  else if RuntimeRestartNeeded then
    WizardForm.FinishedLabel.Caption := CustomMessage('FinishReady') + #13#10#13#10 + CustomMessage('RuntimeRestart')
  else
    WizardForm.FinishedLabel.Caption := CustomMessage('FinishReady');
end;

function GetCustomSetupExitCode: Integer;
begin
  if Failed then
    Result := ExitCodeInstallFailed
  else
    Result := 0;
end;

function AskRemoveData: Boolean;
begin
  Result := ParamPresent('REMOVEDATA');
  if (not Result) and (not UninstallSilent) then
    Result := SuppressibleMsgBox(CustomMessage('AskRemoveData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES;
end;

procedure AbortUninstall(const UninstallReport: String);
var
  MessageText: String;
begin
  MessageText := CustomMessage('UninstallFailed') + #13#10#13#10;
  if FileExists(UninstallReport) then
    MessageText := MessageText + CustomMessage('UninstallFailedReport') + #13#10 + UninstallReport
  else
    MessageText := MessageText + CustomMessage('UninstallFailedNoReport');
  Log('Uninstallation aborted before removing anything; Auditus stays registered so that it can be uninstalled again.');
  if not UninstallSilent then
    SuppressibleMsgBox(MessageText, mbError, MB_OK, IDOK);
  Abort;
end;

{ Runs in usUninstall: after the user confirmed, before Inno removes files and the uninstall entry. Abort here ends the uninstaller
  with a non-zero exit code and leaves the installation registered. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Arguments, UninstallReport: String;
  ResultCode: Integer;
  Started: Boolean;
begin
  if CurUninstallStep <> usUninstall then
    Exit;
  UninstallReport := ExpandConstant('{app}\{#ReportsFolder}\{#UninstallReportPrefix}') + GetDateTimeString('{#ReportTimestampFormat}', #0, #0) + '.txt';
  Arguments := '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\{#ScriptsFolder}\Uninstall-Auditus.ps1') + '"' +
    ' -LogPath "' + UninstallReport + '"';
  if AskRemoveData then
    Arguments := Arguments + ' -RemoveData';
  Log('Uninstall script arguments: ' + Arguments);
  Started := Exec(PowerShellExe, Arguments, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  if not Started then
    Log('Uninstall script could not be started: ' + SysErrorMessage(ResultCode))
  else
    Log('Uninstall script exit code ' + IntToStr(ResultCode));
  if (not Started) or (ResultCode <> 0) then
    AbortUninstall(UninstallReport);
end;
