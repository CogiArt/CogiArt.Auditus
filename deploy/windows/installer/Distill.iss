; Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
;
; Inno Setup wrapper of the Distill installation on a Windows PC (spec 2026-12-14 sections 4, 5, 6 and 12, package P4): one
; Distill-Setup-win-<arch>.exe (flavour web) or Distill-Setup-Store-win-<arch>.exe (flavour store) built by New-DistillPackage.ps1.
; All installation logic stays in the PowerShell scripts of the package (proven by the CI gate); the setup only checks the PC before it
; changes anything, installs the .NET runtime from Microsoft when it is missing, runs scripts\Install-DistillPackage.ps1 hidden, shows
; its progress and finally opens Distill through the launcher as the signed-in user. Modelled on Klacks.Api
; deploy/native/windows/installer/Klacks.iss (without the country page, the .url shortcut and the version comparison).
;
; Order:
;   InitializeSetup    another installed version of Distill (current\RELEASE) -> refused with a message; updates come with P7.
;   PrepareToInstall   ports 5080 and 5095 free or Distill's own (Test-DistillSetupPorts.ps1) -> else refused, naming the program;
;                      .NET: Microsoft.AspNetCore.App and Microsoft.NETCore.App of the pinned major version at or above the pin, in
;                      <InstallLocation of HKLM\SOFTWARE\dotnet\Setup\InstalledVersions\<arch>> or {commonpf64}\dotnet\shared (the
;                      same rule as Get-DistillMissingRuntimes). Missing -> the pinned Microsoft installers (web: downloaded with
;                      their SHA-256; store: carried inside the setup, never downloaded) run with /install /quiet /norestart, the
;                      ASP.NET Core Runtime first, the .NET Runtime only when Microsoft.NETCore.App is still missing; an installer that
;                      ends without the framework in place is run once more with /repair. Success only when the detection holds
;                      afterwards; exit codes go to the setup log, 3010 asks for a restart at the end.
;   ssPostInstall      Install-DistillPackage.ps1 -Unattended -RuntimeMinimum <pin> (64-bit Windows PowerShell 5.1: 64-bit install
;                      mode, so {sys} is the 64-bit System32 for Exec and [Run]); report {app}\Distill-Installation-Report-*.txt.
;   Finish             checkbox "Open Distill" (on): the launcher Open-Distill.ps1 as the original user, never elevated
;                      (runasoriginaluser), hidden through conhost.exe --headless. The Start menu entry "Distill" (all users) runs the
;                      same launcher; Windows starts shortcuts without elevation.
;   Uninstall          Uninstall-Distill.ps1 from {app}\scripts; the data stays unless the user agrees (question, default No) or
;                      /REMOVEDATA is given; a failed script aborts the uninstallation before Inno removes anything.
; The setup passes no -SetupReaderSid: Install-Distill.ps1 grants the read right on the setup code to the account of the elevated
; setup. With over-the-shoulder elevation (a standard user types an administrator's password) that is the administrator; the launcher
; of the standard user then asks Windows once for the read right (Open-Distill.ps1 -GrantSetupRead). Accepted, it needs no second
; channel to learn the original user's SID.
;
; Defines (iscc /D...): Version = x.y.z[-suffix], VersionCore = x.y.z; Arch = x64 or arm64; Flavour = web or store; SourceDir = package
; folder of New-DistillPackage.ps1; RuntimeDir = folder of the Microsoft runtime installers (store); OutputDir; InstalledSizeBytes;
; RuntimeVersion, AspNetCoreFile, AspNetCoreUrl, AspNetCoreSha256, NetCoreFile, NetCoreUrl, NetCoreSha256 = the pin of runtime.json;
; Sign = sign setup and uninstaller (needs /Ssigntool=<command>; package P6, never in the CI gate).
;
; Silent use:  Distill-Setup-win-x64.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=setup.log   (never opens a browser)
;              unins000.exe /VERYSILENT /SUPPRESSMSGBOXES [/REMOVEDATA]                          (keeps the data without /REMOVEDATA)
; Exit codes of the setup: 0 = Distill installed and answering; 1 = refused at the start (another installed version, wrong processor:
; the x64 setup refuses ARM64 Windows, the arm64 setup any other) or the installation script failed (report in {app}); 2 = cancelled;
; 7 = refused before any change (a port held by another program, the .NET runtime could not be downloaded or installed); other values
; are Inno Setup's own. Uninstaller: 0 = removed, non-zero = not removed (Distill stays listed, see the uninstall report in {app}).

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
#ifndef Flavour
  #define Flavour "web"
#endif
#if Flavour == "web"
  #define SetupBaseName "Distill-Setup-win-" + Arch
#elif Flavour == "store"
  #define SetupBaseName "Distill-Setup-Store-win-" + Arch
  #ifndef RuntimeDir
    #error Pass /DRuntimeDir=<folder of the Microsoft runtime installers>
  #endif
#else
  #error Pass /DFlavour=web or /DFlavour=store
#endif
#ifndef SourceDir
  #error Pass /DSourceDir=<package folder of New-DistillPackage.ps1>
#endif
#ifndef OutputDir
  #define OutputDir "."
#endif
#ifndef InstalledSizeBytes
  #error Pass /DInstalledSizeBytes=<bytes of the unpacked program, measured by New-DistillPackage.ps1>
#endif
#ifndef RuntimeVersion
  #error Pass the runtime pin (/DRuntimeVersion, /DAspNetCoreFile, /DAspNetCoreUrl, /DAspNetCoreSha256, /DNetCoreFile, /DNetCoreUrl, /DNetCoreSha256)
#endif

#define ProgramRoot "{commonpf64}\KlacksDistill"
#define PowerShellExe "{sys}\WindowsPowerShell\v1.0\powershell.exe"
#define HealthWaitSeconds "600"
#define ReadyMarker "READY"
#define CompletedMarker "COMPLETED"
#define FailedMarker "FAILED"
#define IconFileName "distill.ico"
#define ReportTimestampFormat "yyyymmdd-hhnnss"
#define InstallReportPrefix "Distill-Installation-Report-"
#define UninstallReportPrefix "Distill-Uninstall-Report-"
#define PortCheckScript "Test-DistillSetupPorts.ps1"
#define CommonScript "DistillInstallCommon.ps1"

[Setup]
AppId={{78535666-E706-45C4-95E1-36C9A86BB505}
AppName=Distill
AppVersion={#Version}
AppPublisher=Heribert Gasparoli
VersionInfoVersion={#VersionCore}
DefaultDirName={commonpf64}\KlacksDistillSetup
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
UninstallDisplayName=Distill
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
english.InstallingStep=Setting up Distill. This can take a few minutes...
english.RuntimeTitle=Installing .NET from Microsoft
english.RuntimeDescription=Distill needs the .NET Runtime and the ASP.NET Core Runtime %1 from Microsoft.
english.RuntimeDownloadFailed=The .NET runtime could not be downloaded from Microsoft:%n%1%n%nPlease check the internet connection and run the setup again. Distill was not installed.
english.RuntimeFailed=The .NET runtime from Microsoft could not be installed (%1). Distill was not installed. Please restart the computer and run the setup again.
english.RuntimeRestart=Windows asks for a restart to finish the installation of .NET. Distill is already running.
english.PortInUse=Port %1 is used by the program %2 (process %3). Distill needs this port. Close that program or change its settings, then run the setup again. Nothing was changed.
english.PortReserved=Port %1 cannot be used on this computer; Windows may reserve it (for example for Hyper-V or WSL). Nothing was changed.
english.CheckFailed=The setup could not check this computer (%1). Nothing was changed.
english.OtherVersionInstalled=Distill %1 is installed on this computer; this setup contains version %2. An installed version of Distill cannot be replaced yet.%n%nUninstall Distill in the Windows settings (Apps > Installed apps) and keep its data. Then run this setup again: it takes the data over.
english.OpenDistill=Open Distill
english.OpenReport=Open the installation report
english.FinishReady=Distill is installed and running. When it opens for the first time, you set the owner password. Later you open Distill from the Start menu ("Distill").
english.FinishFailed=The installation did not finish. The installation report is here:
english.AskRemoveData=Also delete the data of Distill (database with notes and accounts, keys, settings, speech models and backups)?%n%nChoose No to keep the data for a later installation.
english.UninstallFailed=Distill could not be removed completely. It stays in the list of installed apps, so you can start the uninstallation from there again.%n%nPlease restart the computer and then start the uninstallation again.
english.UninstallFailedReport=The uninstallation report is here:
english.UninstallFailedNoReport=No uninstallation report was written.
german.InstallingStep=Distill wird eingerichtet. Das kann einige Minuten dauern...
german.RuntimeTitle=.NET von Microsoft wird installiert
german.RuntimeDescription=Distill braucht die .NET Runtime und die ASP.NET Core Runtime %1 von Microsoft.
german.RuntimeDownloadFailed=Die .NET-Laufzeit konnte nicht von Microsoft geladen werden:%n%1%n%nBitte prüfen Sie die Internetverbindung und starten Sie das Setup erneut. Distill wurde nicht installiert.
german.RuntimeFailed=Die .NET-Laufzeit von Microsoft konnte nicht installiert werden (%1). Distill wurde nicht installiert. Bitte starten Sie den Computer neu und starten Sie das Setup erneut.
german.RuntimeRestart=Windows möchte neu starten, um die Installation von .NET abzuschliessen. Distill läuft bereits.
german.PortInUse=Port %1 wird vom Programm %2 (Prozess %3) verwendet. Distill braucht diesen Port. Beenden Sie dieses Programm oder ändern Sie seine Einstellungen und starten Sie das Setup danach erneut. Es wurde nichts verändert.
german.PortReserved=Port %1 kann auf diesem Computer nicht verwendet werden; Windows reserviert ihn möglicherweise (zum Beispiel für Hyper-V oder WSL). Es wurde nichts verändert.
german.CheckFailed=Das Setup konnte diesen Computer nicht prüfen (%1). Es wurde nichts verändert.
german.OtherVersionInstalled=Auf diesem Computer ist Distill %1 installiert; dieses Setup enthält die Version %2. Eine installierte Version von Distill kann noch nicht ersetzt werden.%n%nDeinstallieren Sie Distill in den Windows-Einstellungen (Apps > Installierte Apps) und behalten Sie dabei die Daten. Starten Sie danach dieses Setup erneut: Es übernimmt die Daten.
german.OpenDistill=Distill öffnen
german.OpenReport=Installationsbericht öffnen
german.FinishReady=Distill ist installiert und läuft. Beim ersten Öffnen legen Sie das Passwort des Owners fest. Später öffnen Sie Distill über das Startmenü ("Distill").
german.FinishFailed=Die Installation wurde nicht abgeschlossen. Der Installationsbericht liegt hier:
german.AskRemoveData=Sollen auch die Daten von Distill gelöscht werden (Datenbank mit Notizen und Konten, Schlüssel, Einstellungen, Sprachmodelle und Sicherungen)?%n%nMit Nein bleiben die Daten für eine spätere Installation erhalten.
german.UninstallFailed=Distill konnte nicht vollständig entfernt werden. Distill bleibt in der Liste der installierten Apps, damit Sie die Deinstallation dort erneut starten können.%n%nBitte starten Sie den Computer neu und starten Sie die Deinstallation danach noch einmal.
german.UninstallFailedReport=Der Deinstallationsbericht liegt hier:
german.UninstallFailedNoReport=Es wurde kein Deinstallationsbericht geschrieben.
french.InstallingStep=Distill est en cours de configuration. Cela peut prendre quelques minutes...
french.RuntimeTitle=Installation de .NET de Microsoft
french.RuntimeDescription=Distill a besoin du .NET Runtime et de l'ASP.NET Core Runtime %1 de Microsoft.
french.RuntimeDownloadFailed=Le runtime .NET n'a pas pu être téléchargé depuis Microsoft :%n%1%n%nVeuillez vérifier la connexion Internet et relancer l'installation. Distill n'a pas été installé.
french.RuntimeFailed=Le runtime .NET de Microsoft n'a pas pu être installé (%1). Distill n'a pas été installé. Veuillez redémarrer l'ordinateur et relancer l'installation.
french.RuntimeRestart=Windows demande un redémarrage pour terminer l'installation de .NET. Distill fonctionne déjà.
french.PortInUse=Le port %1 est utilisé par le programme %2 (processus %3). Distill a besoin de ce port. Fermez ce programme ou modifiez ses paramètres, puis relancez l'installation. Rien n'a été modifié.
french.PortReserved=Le port %1 ne peut pas être utilisé sur cet ordinateur ; Windows le réserve peut-être (par exemple pour Hyper-V ou WSL). Rien n'a été modifié.
french.CheckFailed=L'installation n'a pas pu vérifier cet ordinateur (%1). Rien n'a été modifié.
french.OtherVersionInstalled=Distill %1 est installé sur cet ordinateur ; cette installation contient la version %2. Une version installée de Distill ne peut pas encore être remplacée.%n%nDésinstallez Distill dans les paramètres de Windows (Applications > Applications installées) en conservant les données. Relancez ensuite cette installation : elle reprend les données.
french.OpenDistill=Ouvrir Distill
french.OpenReport=Ouvrir le rapport d'installation
french.FinishReady=Distill est installé et fonctionne. À la première ouverture, vous définissez le mot de passe du propriétaire. Ensuite, vous ouvrez Distill depuis le menu Démarrer (« Distill »).
french.FinishFailed=L'installation ne s'est pas terminée. Le rapport d'installation se trouve ici :
french.AskRemoveData=Supprimer aussi les données de Distill (base de données avec notes et comptes, clés, paramètres, modèles vocaux et sauvegardes) ?%n%nChoisissez Non pour conserver les données pour une installation ultérieure.
french.UninstallFailed=Distill n'a pas pu être entièrement supprimé. Il reste dans la liste des applications installées, afin que vous puissiez relancer la désinstallation depuis celle-ci.%n%nVeuillez redémarrer l'ordinateur, puis relancer la désinstallation.
french.UninstallFailedReport=Le rapport de désinstallation se trouve ici :
french.UninstallFailedNoReport=Aucun rapport de désinstallation n'a été écrit.
italian.InstallingStep=Configurazione di Distill in corso. Può richiedere alcuni minuti...
italian.RuntimeTitle=Installazione di .NET di Microsoft
italian.RuntimeDescription=Distill richiede .NET Runtime e ASP.NET Core Runtime %1 di Microsoft.
italian.RuntimeDownloadFailed=Non è stato possibile scaricare il runtime .NET da Microsoft:%n%1%n%nVerificare la connessione a Internet e avviare di nuovo l'installazione. Distill non è stato installato.
italian.RuntimeFailed=Non è stato possibile installare il runtime .NET di Microsoft (%1). Distill non è stato installato. Riavviare il computer e avviare di nuovo l'installazione.
italian.RuntimeRestart=Windows chiede un riavvio per completare l'installazione di .NET. Distill è già in funzione.
italian.PortInUse=La porta %1 è usata dal programma %2 (processo %3). Distill ha bisogno di questa porta. Chiudere quel programma o modificarne le impostazioni, poi avviare di nuovo l'installazione. Non è stato modificato nulla.
italian.PortReserved=La porta %1 non può essere usata su questo computer; Windows potrebbe riservarla (ad esempio per Hyper-V o WSL). Non è stato modificato nulla.
italian.CheckFailed=L'installazione non ha potuto verificare questo computer (%1). Non è stato modificato nulla.
italian.OtherVersionInstalled=Su questo computer è installato Distill %1; questa installazione contiene la versione %2. Una versione installata di Distill non può ancora essere sostituita.%n%nDisinstallare Distill nelle impostazioni di Windows (App > App installate) conservando i dati. Poi avviare di nuovo questa installazione: riprende i dati.
italian.OpenDistill=Apri Distill
italian.OpenReport=Apri il rapporto di installazione
italian.FinishReady=Distill è installato e in funzione. Alla prima apertura si imposta la password del proprietario. In seguito si apre Distill dal menu Start ("Distill").
italian.FinishFailed=L'installazione non è stata completata. Il rapporto di installazione si trova qui:
italian.AskRemoveData=Eliminare anche i dati di Distill (database con note e account, chiavi, impostazioni, modelli vocali e backup)?%n%nScegliere No per conservare i dati per un'installazione successiva.
italian.UninstallFailed=Non è stato possibile rimuovere completamente Distill. Rimane nell'elenco delle app installate, così da poter avviare di nuovo la disinstallazione da lì.%n%nRiavviare il computer e poi avviare di nuovo la disinstallazione.
italian.UninstallFailedReport=Il rapporto di disinstallazione si trova qui:
italian.UninstallFailedNoReport=Non è stato scritto alcun rapporto di disinstallazione.

[Files]
Source: "{#SourceDir}\*"; DestDir: "{tmp}\package"; Flags: ignoreversion recursesubdirs createallsubdirs deleteafterinstall
Source: "{#SourceDir}\scripts\Uninstall-Distill.ps1"; DestDir: "{app}\scripts"; Flags: ignoreversion
Source: "{#SourceDir}\scripts\{#CommonScript}"; DestDir: "{app}\scripts"; Flags: ignoreversion
Source: "{#SourceDir}\scripts\{#PortCheckScript}"; Flags: dontcopy
Source: "{#SourceDir}\scripts\{#CommonScript}"; Flags: dontcopy
Source: "{#IconFileName}"; DestDir: "{app}"; Flags: ignoreversion
#if Flavour == "store"
Source: "{#RuntimeDir}\{#AspNetCoreFile}"; Flags: dontcopy noencryption
Source: "{#RuntimeDir}\{#NetCoreFile}"; Flags: dontcopy noencryption
#endif

[Icons]
Name: "{autoprograms}\Distill"; Filename: "{sys}\conhost.exe"; Parameters: "--headless ""{sys}\WindowsPowerShell\v1.0\powershell.exe"" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{commonpf64}\KlacksDistill\scripts\Open-Distill.ps1"""; WorkingDir: "{commonpf64}\KlacksDistill\scripts"; IconFilename: "{app}\{#IconFileName}"

[UninstallDelete]
Type: files; Name: "{app}\{#InstallReportPrefix}*.txt"
Type: files; Name: "{app}\{#UninstallReportPrefix}*.txt"

[Run]
Filename: "{sys}\conhost.exe"; Parameters: "--headless ""{sys}\WindowsPowerShell\v1.0\powershell.exe"" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{commonpf64}\KlacksDistill\scripts\Open-Distill.ps1"""; Description: "{cm:OpenDistill}"; Flags: postinstall runasoriginaluser nowait skipifsilent; Check: InstallSucceeded
Filename: "{code:GetReportFile}"; Description: "{cm:OpenReport}"; Flags: postinstall runasoriginaluser shellexec nowait skipifsilent; Check: InstallFailed

[Code]
const
  PollMilliseconds = 500;
  ExitCodeInstallFailed = 1;
  PortCheckFree = 0;
  PortCheckProblem = 1;
  RebootRequiredExitCode = 3010;
  NotStartedExitCode = -1;
  AspNetCoreFramework = 'Microsoft.AspNetCore.App';
  NetCoreFramework = 'Microsoft.NETCore.App';
  ReleaseVersionPrefix = 'version ';
  FieldSeparator = '|';
  ReservedPortKind = 'reserved';
  VersionParts = 4;
  MinVersionParts = 2;
  MaxVersionDigits = 9;

type
  TRuntimeVersion = array[0..3] of Integer;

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

function IsDigits(const Value: String): Boolean;
var
  I: Integer;
begin
  Result := Length(Value) > 0;
  for I := 1 to Length(Value) do
    if (Value[I] < '0') or (Value[I] > '9') then
      Result := False;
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

{ The numeric part of a runtime folder name ("10.0.16", "10.0.0-rc.2" -> 10.0.0) as up to four numbers, missing ones -1; False when
  it is no version of two to four numbers. The rule of ConvertTo-DistillRuntimeVersion in DistillInstallCommon.ps1. }
function ParseRuntimeVersion(const Name: String; var Version: TRuntimeVersion): Boolean;
var
  Count: Integer;
  Part, Rest, Numeric: String;
begin
  Rest := Name;
  Numeric := NextField(Rest, '-');
  for Count := 0 to VersionParts - 1 do
    Version[Count] := -1;
  Count := 0;
  Result := Numeric <> '';
  while Result and (Numeric <> '') do
  begin
    Part := NextField(Numeric, '.');
    if (Count >= VersionParts) or (not IsDigits(Part)) or (Length(Part) > MaxVersionDigits) then
      Result := False
    else
    begin
      Version[Count] := StrToInt(Part);
      Count := Count + 1;
    end;
  end;
  Result := Result and (Count >= MinVersionParts);
end;

function CompareRuntimeVersions(const A, B: TRuntimeVersion): Integer;
var
  I: Integer;
begin
  Result := 0;
  for I := 0 to VersionParts - 1 do
    if A[I] <> B[I] then
    begin
      if A[I] > B[I] then
        Result := 1
      else
        Result := -1;
      Exit;
    end;
end;

{ The folder the apphost takes the runtimes from: the registered install location of this architecture (64-bit registry view in
  64-bit install mode, as Get-DistillDotnetRoot reads it), else dotnet in the 64-bit program folder. }
function DotnetRoot: String;
var
  Location: String;
begin
  if RegQueryStringValue(HKLM, 'SOFTWARE\dotnet\Setup\InstalledVersions\{#Arch}', 'InstallLocation', Location) and
    (Location <> '') and DirExists(Location) then
    Result := RemoveBackslashUnlessRoot(Location)
  else
    Result := ExpandConstant('{commonpf64}\dotnet');
end;

{ True when a version of the framework with the major version of the pin, at or above the pin, is installed. }
function FrameworkPresent(const Framework: String): Boolean;
var
  Find: TFindRec;
  Root: String;
  Pin, Installed: TRuntimeVersion;
begin
  Result := False;
  if not ParseRuntimeVersion('{#RuntimeVersion}', Pin) then
    RaiseException('The runtime pin {#RuntimeVersion} is no version.');
  Root := DotnetRoot + '\shared\' + Framework + '\';
  if FindFirst(Root + '*', Find) then
  try
    repeat
      if ((Find.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and ParseRuntimeVersion(Find.Name, Installed) and
        (Installed[0] = Pin[0]) and (CompareRuntimeVersions(Installed, Pin) >= 0) then
        Result := True;
    until not FindNext(Find);
  finally
    FindClose(Find);
  end;
end;

function PresenceText(Present: Boolean): String;
begin
  if Present then
    Result := 'present'
  else
    Result := 'missing';
end;

{ The version of the installed Distill (line "version x.y.z" of current\RELEASE), or '' when none is installed. }
function InstalledVersion: String;
var
  Lines: TArrayOfString;
  I: Integer;
begin
  Result := '';
  if LoadStringsFromFile(ExpandConstant('{#ProgramRoot}\current\RELEASE'), Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do
      if Copy(Lines[I], 1, Length(ReleaseVersionPrefix)) = ReleaseVersionPrefix then
        Result := Trim(Copy(Lines[I], Length(ReleaseVersionPrefix) + 1, Length(Lines[I])));
end;

{ Another installed version is refused (Install-Distill.ps1 refuses it as well); the same version may be installed again. }
function InitializeSetup: Boolean;
var
  Installed: String;
begin
  Result := True;
  Installed := InstalledVersion;
  Log('Installed Distill version: "' + Installed + '", this setup: {#Version}');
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

{ Runs Test-DistillSetupPorts.ps1; '' when ports 5080 and 5095 can be used, else the message naming the program or the reservation. }
function CheckPorts: String;
var
  ResultFile, Arguments, Line, Kind, Port, ProcessId: String;
  Lines: TArrayOfString;
  Code: Integer;
begin
  Result := '';
  ExtractTemporaryFile('{#CommonScript}');
  ExtractTemporaryFile('{#PortCheckScript}');
  ResultFile := ExpandConstant('{tmp}\distill-port-check.txt');
  Arguments := '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\{#PortCheckScript}') + '" -ResultPath "' + ResultFile + '"';
  if not Exec(PowerShellExe, Arguments, ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, Code) then
  begin
    Result := FmtMessage(CustomMessage('CheckFailed'), [SysErrorMessage(Code)]);
    Exit;
  end;
  Line := '';
  if LoadStringsFromFile(ResultFile, Lines) and (GetArrayLength(Lines) > 0) then
    Line := Lines[0];
  Log('Port check: exit code ' + IntToStr(Code) + ', "' + Line + '"');
  if Code = PortCheckFree then
    Exit;
  if Code <> PortCheckProblem then
  begin
    if Line = '' then
      Line := 'exit code ' + IntToStr(Code);
    Result := FmtMessage(CustomMessage('CheckFailed'), [Line]);
    Exit;
  end;
  Kind := NextField(Line, FieldSeparator);
  Port := NextField(Line, FieldSeparator);
  if Kind = ReservedPortKind then
    Result := FmtMessage(CustomMessage('PortReserved'), [Port])
  else
  begin
    ProcessId := NextField(Line, FieldSeparator);
    Result := FmtMessage(CustomMessage('PortInUse'), [Port, Line, ProcessId]);
  end;
end;

#if Flavour == "web"
{ Web flavour: downloads the needed installers of the pin into the temporary folder; DownloadTemporaryFile checks their SHA-256 and raises on any
  difference. '' on success, else the message. }
function FetchRuntimeInstallers(AspNetCore, NetCore: Boolean): String;
begin
  Result := '';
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
  Result := '';
  AspNetCoreMissing := not FrameworkPresent(AspNetCoreFramework);
  NetCoreMissing := not FrameworkPresent(NetCoreFramework);
  Log('Runtime check in ' + DotnetRoot + ' against {#RuntimeVersion}: ' + AspNetCoreFramework + ' ' + PresenceText(not AspNetCoreMissing) +
    ', ' + NetCoreFramework + ' ' + PresenceText(not NetCoreMissing));
  if not (AspNetCoreMissing or NetCoreMissing) then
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
    if not (FrameworkPresent(AspNetCoreFramework) and FrameworkPresent(NetCoreFramework)) then
      Result := FmtMessage(CustomMessage('RuntimeFailed'), [Trim(Details)]);
  finally
    if not WizardSilent then
      RuntimePage.Hide;
  end;
end;

{ Before any change: ports, then the .NET runtime. A non-empty answer stops the setup (exit code 7) with that message. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := CheckPorts;
  if Result = '' then
    Result := EnsureRuntime;
  if Result <> '' then
    Log('Setup stopped before any change: ' + Result);
end;

function NeedRestart: Boolean;
begin
  Result := RuntimeRestartNeeded;
end;

function GetReportFile(Param: String): String;
begin
  Result := ReportFile;
end;

function InstallSucceeded: Boolean;
begin
  Result := not Failed;
end;

function InstallFailed: Boolean;
begin
  Result := Failed;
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

  InstallStatusFile := ExpandConstant('{tmp}\distill-install-status.txt');
  DeleteFile(InstallStatusFile);
  ReportFile := ExpandConstant('{app}\{#InstallReportPrefix}') + GetDateTimeString('{#ReportTimestampFormat}', #0, #0) + '.txt';
  Arguments := '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\package\scripts\Install-DistillPackage.ps1') + '"' +
    ' -Unattended -ReportPath "' + ReportFile + '" -StatusFile "' + InstallStatusFile + '"' +
    ' -HealthTimeoutSeconds {#HealthWaitSeconds} -RuntimeMinimum {#RuntimeVersion}';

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
  Log('Uninstallation aborted before removing anything; Distill stays registered so that it can be uninstalled again.');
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
  UninstallReport := ExpandConstant('{app}\{#UninstallReportPrefix}') + GetDateTimeString('{#ReportTimestampFormat}', #0, #0) + '.txt';
  Arguments := '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\scripts\Uninstall-Distill.ps1') + '"' +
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
