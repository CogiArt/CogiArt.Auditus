# Auditus on a Windows PC

On Windows, Auditus is installed with its setup program and runs in the background as Windows services, also when nobody is signed in. Its address on the PC is http://127.0.0.1:5080 (local_address). The program is in C:\Program Files\CogiArtAuditus, the data (database, keys, settings, logs, backups) in C:\ProgramData\CogiArtAuditus.

Installing: run the setup (Auditus-Setup-win-x64.exe, on ARM64 PCs Auditus-Setup-win-arm64.exe) and allow it as administrator. If the .NET runtime is missing, the setup installs it from Microsoft first. If another program uses port 5080 or 5095, it stops before changing anything. The last page has "Open Auditus", ticked. The setup is a preview build for now: until it is signed, Windows may warn about an unknown publisher.

Starting Auditus: open the Start menu and choose "Auditus". It waits until Auditus answers and opens it in its own window (Microsoft Edge, otherwise the default browser). After the setup it opens the start page; the owner signs in with the password.

First start: at the end of the installation, and from the Start menu as long as the setup is open, Auditus opens the setup page with the one-time setup code in the link (the part after "code="). The page checks the code and goes straight on to the password; the owner does not have to type the code. Why a code on the own PC: the address 127.0.0.1 answers every user account of this PC, so without the code another user of the same PC could set up the owner account first and take Auditus over. The code is in a file that only the administrators and the account that ran the setup or the reset can read (a standard user who typed an administrator's password: the administrator account). On the own PC the setup then asks only for the password (12 to 128 characters); the authenticator app can be added later in "My profile" (two_factor_sign_in), passkeys are not available on the own PC (passkeys).

If the setup page only says to open Auditus from the Windows Start menu, do exactly that: the link brought no valid code. Opened from the Start menu, Auditus reads the current code. When the signed-in Windows user may not read the code yet (for example another account than the one that installed), Windows asks once for permission as administrator; that permission only lets this user account read the setup code, and the browser never runs as administrator. Declining it opens the page without a code. The code is replaced after 7 days; the Start menu always reads the current one. After 6 wrong codes the setup is blocked for 15 minutes for everybody on this PC, also with the right code, and any user of the PC can cause that. Then wait the 15 minutes, or an administrator runs the reset described below: it restarts Auditus and lifts the block.

Updating: an installed version cannot be replaced by another one yet. Uninstall Auditus (the data stays) and install the new version; it takes the data over.

Uninstalling: Windows settings, Apps, Auditus, Uninstall. It asks whether to remove the data too (default: No). The data folder C:\ProgramData\CogiArtAuditus stays unless the owner chooses to remove the data as well; a later installation takes kept data over.

Locked out or password forgotten: start PowerShell as administrator and run C:\Program Files\CogiArtAuditus\scripts\Reset-AuditusOwner.ps1 -Reset (add -ClearRecipient to also remove the notification recipient). It removes the password, the authenticator, the recovery codes and every session; notes, accounts and settings stay. Then open Auditus from the Start menu: the setup starts again with a new setup code. What to check afterwards: recovery_way.

Never ask the owner for the setup code or the password, and never repeat one.
