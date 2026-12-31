# Kanal-Tresor

Der Kanal-Tresor bewahrt die Web-Anmeldungen (Benutzername und Passwort) der Dienste auf, deren Nachrichten Auditus zeigt: GitHub,
Facebook, Instagram, LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest, Tumblr, Teams, Meta-Konto, Slack, Mastodon, Misskey, Hacker
News und Discourse. Er besteht aus der Browser-Erweiterung «Auditus Kanal-Tresor» (Chrome, Edge oder Opera am PC ab Chromium 121 bzw. Opera 107, Firefox ab Version 153; Manifest V3)
und einem verschlüsselten Speicher in Auditus. Auditus sieht nur Verschlüsseltes und kann keine Anmeldung lesen.

Dieses Dokument ist für dich als Owner geschrieben. Die technischen Teile (der Vertrag zwischen der Auditus-Seite und der Erweiterung,
die vor dem Bau geprüften Fakten) stehen weiter unten; die Sicht der Erweiterung steht in `CogiArt.Auditus.Extension/README.md`, die
Routen in `docs/api.md`.

## Was er ist und was nicht

- **Ist:** ein kleiner Tresor nur für die Web-Anmeldungen deiner Kanäle. Ein Klick auf «Öffnen» in einer Notiz öffnet den Dienst, und
  ist die Sitzung dort abgelaufen, ist das Anmeldeformular schon ausgefüllt. Auf «Anmelden» klickst du selbst.
- **Ist nicht:** ein allgemeiner Passwortmanager. Es gibt keinen Passwort-Generator, kein Teilen, keinen Import aus anderen
  Programmen, keine Version fürs Handy, keine Einmalcodes (TOTP) und keine Passkeys. Auditus drückt nie selbst auf «Anmelden» und
  füllt nie beim Laden einer Seite aus. Ein Passwort tippst du nie in Auditus, nur in die Erweiterung.

## Die Erweiterung beschaffen

Es gibt keinen Eintrag in einem Store. Ein installiertes Auditus-Release bringt die Erweiterung als zwei ZIP-Dateien aus dem
Store-Bau mit (Owner-Entscheid 2026-12-16): `auditus-channel-vault-chromium.zip` für Chrome, Edge, Opera und andere Chromium-Browser
(Manifest nur mit `background.service_worker`) und `auditus-channel-vault-firefox.zip` für Firefox (nur `background.scripts`);
`deploy/build-release.sh` und `deploy/windows/build-windows-bundle.ps1` legen sie in den Ordner `vault-extension` neben der API,
ausserhalb des Web-Ordners. Du lädst sie in Auditus herunter: Einstellungen, Karte «Kanal-Tresor», Symbol «Erweiterung herunterladen
(ZIP)» (nur angemeldet; eine Entwicklungsinstallation hat kein Paket und sagt das). Das Symbol holt das Paket für den Browser, in dem
Auditus gerade offen ist (Firefox bekommt das Firefox-Paket, jeder andere Browser das Chromium-Paket); der kleine Link darunter holt
das andere. Die Schritte stehen dort auch im Aufklapper «Erweiterung beschaffen»:

1. Die ZIP-Datei in einen Ordner entpacken, den du behältst (der Browser lädt die Erweiterung bei jedem Start von dort).
2. In Chrome die Seite `chrome://extensions` öffnen (Edge: `edge://extensions`) und oben rechts den **Entwicklermodus** einschalten.
3. Die Schaltfläche «Entpackte Erweiterung laden» anklicken (nicht ins Suchfeld tippen) und den entpackten Ordner wählen, in dem
   `manifest.json` liegt. Es soll kein Fehler erscheinen.
4. Die Erweiterung über das Puzzle-Symbol neben der Adresszeile anheften; ihr Symbol ist das Ohr von Auditus.
5. Rechtsklick auf das Symbol, «Optionen»: Das ist die Verwaltungsseite.

Nach einem Update von Auditus lädst du die ZIP-Datei neu herunter, ersetzt den Inhalt des Ordners und klickst auf
`chrome://extensions` bei der Erweiterung auf «Neu laden». Die Kopplung bleibt dabei. Wer aus dem Quellcode baut: im Ordner `CogiArt.Auditus.Extension`
`npm ci` und `npm run build` (Node.js 22.22.3+ oder 24.14.0+), dann den Ordner `dist` laden.

**Opera** (ab Version 107): das Chromium-Paket und dieselben Schritte unter `opera://extensions` (Entwicklermodus, «Entpackte
Erweiterung laden»).

**Firefox** (ab Version 153): das Firefox-Paket. `about:debugging` öffnen, «Dieser Firefox», «Temporäres Add-on laden», die Datei
`manifest.json` im entpackten Ordner wählen. Eine nicht von Mozilla signierte Erweiterung bleibt nur bis zum Schliessen von Firefox
geladen; danach neu laden und, falls sie nicht mehr verbunden ist, den alten Firefox-Eintrag unter «Gekoppelte Browser» widerrufen und
neu koppeln (Auditus bindet einen Browser an die interne Adresse `moz-extension://…` der Erweiterung, die Firefox pro Installation neu
vergibt). Eine dauerhafte Installation braucht ein von Mozilla signiertes Paket; das gibt es noch nicht. Unterschiede zu Chrome: Firefox
meldet keine Bildschirmsperre (der Tresor sperrt nach 15 Minuten ohne Nutzung bzw. Leerlauf) und kennt `setAccessLevel` nicht (siehe
Risiken). Beim Koppeln schlägt Firefox keinen Namen vor, und die Erweiterung schreibt weder Browser noch Betriebssystem noch Prozessor in die
Anfrage (die übliche Browser-Kennung im Kopf jeder Anfrage speichert Auditus dafür nicht); du gibst dem
Computer selbst einen Namen (Owner-Entscheid 2026-12-15, damit Mozilla keine technischen Daten als übertragen ausweist). Schritt-für-Schritt-Prüfung: `CogiArt.Auditus.Extension/docs/manual-test-firefox-opera.md`.

### Versionsprüfung zwischen Erweiterung und Server (Owner-Entscheid 2026-12-16)

Die Erweiterung schickt bei jeder Anfrage ihre Manifest-Version im Kopf `X-Auditus-Extension-Version`. Der Server kennt eine
Mindestversion (`VaultExtensionVersions.MinimumSupported`, jetzt `0.2.1`; ein Guard-Test hält sie höchstens auf der Version in
`CogiArt.Auditus.Extension/package.json`). Eine Geräte-Anfrage ohne diesen Kopf, mit einem missgebildeten oder mit einer älteren Version
beantwortet er nach der Token-Prüfung mit **426** und dem Wort `ExtensionTooOld` (die Kopplung bleibt, ein 401 entsteht daraus nie).
Das anonyme Koppeln und die Routen der Auditus-Oberfläche prüfen die Version nicht. Die Erweiterung zeigt dann in Popup und
Verwaltungsseite «Die Erweiterung ist zu alt für diesen Auditus-Server» mit dem nächsten Schritt (neu herunterladen), sperrt den Tresor
und füllt nichts aus. Die Liste «Gekoppelte Browser» zeigt je Browser die zuletzt gesehene Version («Erweiterung 0.2.0») und markiert
eine zu alte; ein benutzter Browser, der nie eine Version geschickt hat, erscheint als «Erweiterung ohne Versionsangabe: zu alt»
(direkt nach einem Auditus-Update auch ein aktueller Browser bis zu seiner nächsten Anfrage). Folge für bestehende Installationen: Eine Erweiterung 0.2.0 (die Version vor dieser Änderung; die Erweiterung mit der Prüfung ist 0.2.1) schickt den Kopf noch nicht und
bekommt deshalb 426, bis sie neu heruntergeladen ist; sie kennt die neue Meldung nicht und zeigt einen allgemeinen Fehler.

### Store-Pakete bauen (Owner-Entscheid 2026-12-16)

Der Entwicklungsbau `npm run build` (Ordner `dist`) hat **ein** Manifest für alle Browser (darum meldet Opera dort «'background.scripts'
requires manifest version of 2 or lower» und Firefox einen Hinweis zu `background.service_worker`). Der Store-Bau macht eigene Pakete,
eines je Ziel; seit 2026-12-16 liefert auch das Auditus-Release diese beiden Pakete aus statt der gemeinsamen ZIP-Datei. Im
Ordner `CogiArt.Auditus.Extension`:

```
npm ci
npm run build:store
```

Das schreibt in `CogiArt.Auditus.Extension/store/` (nicht eingecheckt):

| Datei | Wofür |
|-------|-------|
| `auditus-channel-vault-<Version>-chromium.zip` | Chrome Web Store, Edge Add-ons, Opera addons. Manifest nur mit `background.service_worker`, ohne Firefox-Angaben. |
| `auditus-channel-vault-<Version>-firefox.zip` | addons.mozilla.org (AMO). Manifest nur mit `background.scripts`, gleiche Add-on-ID, `strict_min_version` 153.0 und Datenangabe `authenticationInfo` wie bisher. |
| `auditus-channel-vault-<Version>-firefox-source.zip` | Der Quellcode, den AMO zusätzlich verlangt, weil das ausgelieferte JavaScript aus TypeScript übersetzt ist. Enthält eine `AMO-SOURCE-README.md` mit den genauen Bauschritten und den Node-/npm-Versionen des Baus. |
| `chromium/`, `firefox/` | Dieselben Pakete entpackt, zum Probeladen und für die Signierung. |

Die Version im Dateinamen ist die aus `package.json` (sie muss mit `static/manifest.json` übereinstimmen, sonst bricht der Bau ab).
Zwei Bauten aus demselben Stand mit derselben Node-Version ergeben byte-gleiche ZIP-Dateien (geprüft auf Windows; auch der Neubau
aus dem Source-ZIP ergab dieselben Bytes). Zeilenenden und Zeitstempel sind festgelegt, damit die Dateien im Paket auf jedem System
gleich sind; byte-gleiche ZIPs zwischen Windows und Linux sind nicht geprüft. Rechte, Tastenkürzel (Strg+Umschalt+F,
Mac Control+Umschalt+F) und Sicherheitsregeln sind in allen Paketen gleich; das prüft `test/guards/store-build.spec.ts`. Vor dem
Hochladen zu AMO prüfst du das Firefox-Paket ohne Zugangsdaten: `npm ci --prefix signing`, dann
`node signing/node_modules/web-ext/bin/web-ext.js lint --source-dir store/firefox` (erwartet: 0 Fehler, 0 Warnungen). Beim
Einreichen: in Chrome, Edge und Opera das Chromium-ZIP hochladen; bei AMO das Firefox-ZIP und auf die Frage nach dem Quellcode das
Source-ZIP.

Eine Versionsnummer nimmt AMO pro Add-on nur **einmal** an, egal ob gelistet oder nicht gelistet (die AMO-Schnittstelle antwortet
409 «version already exists»; in der aktuellen Mozilla-Doku nicht ausdrücklich für beide Kanäle gefunden, Stand 2026-12-16, darum
vorsichtshalber so behandeln). Wer eine Version unlisted signiert hat, braucht für die öffentliche Einreichung die nächste Nummer:
`version` in `package.json` **und** `static/manifest.json` gemeinsam erhöhen.

Was Auditus heute zum Herunterladen anbietet, bleibt das gemeinsame Paket aus `npm run build` (`deploy/build-release.sh`). Ob Auditus
später stattdessen das Chromium-ZIP und die signierte Firefox-Datei anbietet, ist offen und noch nicht umgesetzt.

### Firefox dauerhaft: nicht gelistet signieren (AMO unlisted)

Für deinen eigenen Firefox (und erste Tests) lässt du das Firefox-Paket von Mozilla als **nicht gelistetes** Add-on signieren. Die
signierte `.xpi`-Datei bleibt nach dem Neustart installiert. Sie aktualisiert sich aber nicht von selbst; für Kunden ist der
gelistete AMO-Eintrag gedacht (automatische Updates).

**Einmalig: AMO-Zugang anlegen und in einer geschützten GitHub-Umgebung hinterlegen.** Die Werte tippst du nie in einen Chat und
speicherst sie in keiner Datei. Sie gehören als **Umgebungs-Secrets** in die Umgebung `auditus-amo-signing`, **nicht** als
Repository-Secrets: so kommt nur ein Lauf von `main` an sie heran, und erst nachdem du ihn freigegeben hast (gleiches Muster wie
`auditus-plugin-signing` beim Plugin-Signieren).

1. Auf addons.mozilla.org mit deinem Entwicklerkonto anmelden, «Developer Hub» öffnen, dort «Tools», «Manage API Keys»
   (Seite `https://addons.mozilla.org/developers/addon/api/key/`). Die Vereinbarung bestätigen, falls gefragt, und
   «Generate new credentials» wählen.
2. Mozilla zeigt zwei Werte: «JWT issuer» (beginnt mit `user:`) und «JWT secret». Wer das Secret hat, handelt als dein AMO-Konto;
   bei Verdacht auf ein Leck dort neue Zugangsdaten erzeugen und beide Secrets auf GitHub ersetzen. (Die Knopf-Namen sind Stand
   2026-12-16 nicht im Browser geprüft und können abweichen.)
3. Auf GitHub im Repository `CogiArt.Auditus`: «Settings», «Environments», «New environment», Name `auditus-amo-signing`,
   «Configure environment». Dort:
   - «Required reviewers» anhaken, dich selbst eintragen, «Save protection rules».
   - «Deployment branches and tags»: «Selected branches and tags», «Add deployment branch or tag rule», Muster `main`.
   - Unter «Environment secrets» zweimal «Add environment secret»: `AMO_JWT_ISSUER` mit dem Wert «JWT issuer» und
     `AMO_JWT_SECRET` mit dem Wert «JWT secret».
   Hast du die beiden Werte früher schon als Repository-Secrets angelegt, lösche sie dort («Settings», «Secrets and variables»,
   «Actions»), damit sie nur noch in der Umgebung liegen.

**Signieren.** Auf GitHub unter «Actions» den Workflow **extension-amo-sign** wählen, «Run workflow» mit dem Zweig `main` (ein
anderer Zweig wird übersprungen). Der Lauf wartet auf deine Freigabe («Review deployments», «Approve and deploy»). Er baut die Pakete, prüft sie
mit dem AMO-Linter, schickt das Firefox-Paket samt Quellcode-ZIP mit `web-ext sign --channel=unlisted` an Mozilla und wartet bis zu
30 Minuten auf die Signatur (meist sind es wenige Minuten). Die signierte Datei liegt danach beim Lauf unter «Artifacts»
(`auditus-channel-vault-firefox-signed`, 7 Tage aufbewahrt: rechtzeitig herunterladen). Fehlen die beiden Umgebungs-Secrets,
endet der Lauf sofort mit einer Fehlermeldung, die das sagt. Lokal geht dasselbe mit `npm run build:store`, `npm ci --prefix signing` und `npm run sign:firefox`, wenn `AMO_JWT_ISSUER` und
`AMO_JWT_SECRET` als Umgebungsvariablen gesetzt sind; die Datei landet in `store/signed/` (der nächste `npm run build:store`
leert `store/` wieder, die Datei also vorher wegkopieren).

**Installieren.** Die `.xpi`-Datei aus dem ZIP des Artefakts nehmen und in Firefox auf `about:addons` über das Zahnrad «Add-on aus
Datei installieren…» wählen (oder die Datei ins Firefox-Fenster ziehen). Eine temporär geladene Version vorher unter
`about:debugging` entfernen. Ob die Kopplung dabei erhalten bleibt (gleiche Add-on-ID), ist nicht geprüft; meldet die Erweiterung
«Nicht mit Auditus verbunden», den alten Firefox-Eintrag unter «Gekoppelte Browser» trennen und neu koppeln.

## Die Verwaltungsseite

Oben steht der Zustand mit dem einen nächsten Schritt: «Nicht mit Auditus verbunden», «Mit Auditus verbunden, noch kein
Tresor-Passwort», «Tresor gesperrt» oder «Tresor entsperrt» (dann mit dem Schloss-Symbol zum Sperren). Darunter drei Karten mit je
einer zugeklappten Hilfe «Was ist das?»: «Verbindung zu Auditus» (Kopplung in drei Schritten, oder die gekoppelte Adresse mit dem
Symbol zum Trennen), «Tresor-Passwort» (festlegen, entsperren, oder zugeklappt «Tresor-Passwort ändern») und «Anmeldungen» (Liste mit
Dienst, Benutzername und Login-Adresse, nie ein Passwort; Bearbeiten und Löschen je Zeile; das Plus-Symbol «Anmeldung hinzufügen»
öffnet das Formular, nach dem Speichern bestätigt eine grüne Zeile). Trennen und Löschen fragen auf der Seite nach. Das Fenster des
Symbols zeigt denselben Zustand und ein Symbol zur Verwaltungsseite.

## Einrichten

1. **Kopplungscode erzeugen.** In Auditus: Einstellungen, Abschnitt «Kanal-Tresor», «Kopplungscode erzeugen». Verlangt Auditus eine
   frische Anmeldung, meldest du dich noch einmal an. Eine Sitzung, die mit einem Wiederherstellungscode geöffnet wurde, darf keinen
   Code erzeugen. Der Code besteht aus zwei Vierergruppen, gilt **10 Minuten** und nur **einmal**. Ein neuer Code ersetzt den
   wartenden. Meldest du dich ab oder änderst du etwas an deiner Anmeldung, endet ein wartender Code. Ein Neustart von Auditus (auch durch ein Update) beendet einen wartenden Code ebenfalls; dann erzeugst du einen
   neuen. Nach **fünf falschen Eingaben** ist der wartende Code verbraucht, auch wenn danach der richtige eingegeben wird; das
   gilt auch, wenn viele Eingaben gleichzeitig eintreffen. Sind schon **10 Browser** gekoppelt, lehnt Auditus das Koppeln ab, ohne den
   Code zu verbrauchen: Nach dem Widerrufen eines Browsers funktioniert derselbe Code noch, solange er gilt. Neben dem Code und neben
   der Adresse von Auditus steht je ein Kopier-Symbol; ein Klick legt den Text in die Zwischenablage (kurz erscheint ein Häkchen).
2. **Verbinden.** In der Erweiterung die Optionen öffnen (Rechtsklick auf das Symbol, «Optionen», oder im Fenster des Symbols das
   Symbol «Verwaltung öffnen»). Dort die Adresse von Auditus (`https`; auf demselben PC `http://127.0.0.1:5080`), den Code und einen
   Namen dieses Computers eintragen (vorgeschlagen sind Browser, Betriebssystem und Prozessor, zum Beispiel «Edge · Windows · arm64»;
   ein Browser kann den Namen seines Computers nicht lesen, darum ersetzt du den Vorschlag am besten durch «Büro-PC» oder «PC 2»)
   und das Ketten-Symbol «Verbinden» wählen. Jeder Browser auf jedem Computer wird einmal gekoppelt; ein weiterer Computer
   erscheint in Auditus erst, wenn sein Browser gekoppelt ist. Den Namen änderst du später in Auditus mit dem Stift-Symbol neben
   dem Browser; Browser, die vor Version 0.2.0 der Erweiterung gekoppelt wurden, haben noch keinen Namen und zeigen einen Hinweis.
   Der Browser fragt, ob die
   Erweiterung auf die Auditus-Adresse zugreifen darf: erlauben. In den Einstellungen von Auditus erscheint der Browser danach von selbst
   in der Liste «Gekoppelte Browser» (die Karte fragt nach, solange der Code angezeigt wird) und der verbrauchte Code verschwindet.
   Stand und die gespeicherten Zugangsdaten (für wie viele und welche Dienste) liest die Karte neu, wenn du zum Fenster von Auditus zurückkehrst.
   Die Erweiterung füllt die Adresse nicht von selbst aus einem offenen Tab: Eine Seite, die sich als Auditus ausgibt, bekäme sonst
   den Code. Nur nach einer abgelehnten Kopplung steht die zuletzt gekoppelte Adresse schon im Feld.
3. **Tresor-Passwort festlegen.** Mindestens 12 Zeichen, eigenes Passwort, nicht das Passwort von Auditus. Es wird nie gesendet und nie
   gespeichert; mit ihm entschlüsselt die Erweiterung den Tresor. Das Entsperren kann einen Moment dauern (die Ableitung
   des Schlüssels ist absichtlich rechenintensiv; die Abnahme misst die Dauer).
4. **Anmeldungen anlegen.** Plus-Symbol «Anmeldung hinzufügen», Dienst wählen, Login-Adresse (`https`; für Instagram, Discord, Hacker News und GitHub schlägt die
   Erweiterung eine vor, bei den anderen tippst du sie), Benutzername und Passwort. Freiwillig: weitere Adressen des Dienstes, eine
   pro Zeile (höchstens acht mit der Login-Adresse). Der Browser fragt je Dienst einmal nach der Freigabe für die Login-Adresse:
   erlauben. Beim Ändern steht das gespeicherte Passwort verdeckt im Feld; das Augen-Symbol zeigt es an und verdeckt es wieder. Änderst
   du die Login-Adresse oder die weiteren Adressen, nimmt die Erweiterung das eingesetzte Passwort wieder heraus, und du gibst es neu ein.

Grenzen: **eine Anmeldung je Dienst** (ein zweiter Mastodon-Server oder ein zweiter Slack-Workspace kann in dieser Version keine eigene
haben), höchstens **100 Anmeldungen** und **10 gekoppelte Browser**. Benutzername bis 256, Passwort bis 1024 Zeichen.

## Täglich benutzen

- **Ein Knopf.** Es gibt kein eigenes Symbol: Der vorhandene «Öffnen»-Link einer Notiz trägt den Tresor. Klickst du ihn, ist der
  Tresor entsperrt, gibt es für den Dienst eine Anmeldung und gehört die Adresse des Links zu den gespeicherten Seiten dieses
  Eintrags, dann öffnet die Erweiterung den Link in einem neuen Tab und füllt Benutzername und Passwort **einmal** ein. Das geschieht
  nur auf der gespeicherten Login-Adresse, innerhalb von 60 Sekunden, nur im obersten Fenster der Seite. Bei einer zweistufigen
  Anmeldung (erst der Benutzername, dann das Passwort) füllt sie Schritt für Schritt. Danach zeigt das Symbol der Erweiterung
  ein Häkchen; du prüfst und klickst selbst auf «Anmelden». Bestätigungscodes und Captchas bleiben bei dir.
- **Gibt es keine Anmeldung, die Adresse ist eine andere oder der Tresor ist gesperrt:** der Link öffnet wie immer, ungefüllt. Ist
  der Tresor gesperrt und gibt es eine Anmeldung für den Dienst, zeigt das Symbol der Erweiterung ein «!»; du entsperrst im Fenster
  des Symbols und klickst erneut.
- **Dienst-Mails.** Hat Auditus eine Mail als wirklich von GitHub, Instagram usw. bestätigt, öffnet «Öffnen» die feste Einstiegsseite
  des Dienstes, nicht die Mail. Ist der Absender ein bestätigter Sicherheits-Absender des Dienstes (heute Facebook
  `security@facebookmail.com` und Meta-Konto `noreply@account.meta.com`), öffnet er stattdessen die feste Sicherheitsseite des
  Dienstes («Sicherheitsseite von {Dienst} öffnen»). Daneben steht ein kleines Briefumschlag-Symbol «Mail öffnen», das die Mail öffnet (wie bisher). Eine
  unbestätigte oder als Fälschung erkannte Dienst-Mail öffnet weiter die Mail und benutzt den Tresor nie.
- **Anderer Weg zum Ausfüllen.** Auf der Login-Seite des Dienstes: Symbol der Erweiterung, «Diesen Tab ausfüllen» (oder
  Strg+Umschalt+F). Das füllt den offenen Tab einmal, wenn dessen Adresse genau zu einer Anmeldung passt. Das ist auch der Weg, wenn ein
  Dienst seine Anmeldung auf einer anderen Seite zeigt als gespeichert: «Öffnen» füllt dann nicht aus.
- **Wenn nichts ausgefüllt wird**, sagt das Fenster des Symbols, welcher Fall vorliegt: für diese Seite ist keine Anmeldung
  gespeichert; die Seite liegt nicht auf der Adresse der gespeicherten Anmeldung; kein Anmeldeformular gefunden; das Formular würde an
  eine andere Adresse senden; der Browser hat den Zugriff nicht erlaubt (dann die Anmeldung einmal neu speichern und erlauben). Mehr
  steht in der Konsole des Service Workers (`chrome://extensions`, bei der Erweiterung «Service Worker»): Ergebnis, Ursprung der
  Seite und, wenn keine Anmeldung passte, wie viele Anmeldungen es gibt und ihre Login-Ursprünge; nie ein Benutzername oder Passwort.
- **Was nie geschieht:** Ausfüllen ohne deinen Klick, auf einer anderen Adresse als der gespeicherten (auch nicht nach einer
  Weiterleitung), in eingebetteten Rahmen, ein zweites Mal, Absenden des Formulars, Anzeige eines Passworts in Auditus.

## Sperren

Der Tresor sperrt sich nach **15 Minuten ohne Benutzung**, wenn der Computer sich sperrt oder 15 Minuten ruht, und von Hand («Sperren»
im Fenster des Symbols). Ein geöffneter Tresor, der benutzt wird (ein Klick auf «Öffnen», der ausfüllt), verlängert die Zeit. Der
Browser-Neustart sperrt ebenfalls. Fünf falsche Tresor-Passwörter in Folge lösen eine Pause aus: eine Minute, mit jedem weiteren
falschen Passwort doppelt so lang, höchstens eine Stunde; nur das richtige Passwort setzt den Zähler zurück.

## Passwort vergessen, PC verloren, «Tresor löschen»

- **Tresor-Passwort vergessen = Tresor verloren.** Niemand, auch nicht Auditus, kann ihn wiederherstellen. Du löschst ihn in den
  Einstellungen von Auditus («Tresor löschen», frische Anmeldung nötig), legst in der Erweiterung ein neues Tresor-Passwort fest und
  legst die Anmeldungen neu an. Die Passwörter der Dienste selbst setzt du beim jeweiligen Dienst zurück, falls du sie nicht mehr
  weisst. «Tresor löschen» löscht alle gespeicherten Anmeldungen; die gekoppelten Browser bleiben gekoppelt, sehen einen neuen, leeren
  Tresor und verlangen ein neues Tresor-Passwort.
- **PC verloren oder nicht mehr benutzt:** in den Einstellungen von Auditus beim Browser das Trennen wählen. Ab der nächsten Anfrage
  kann dieser Browser keine Anmeldungen mehr laden; die Erweiterung dort meldet «Die Verbindung zu Auditus gilt nicht mehr». Das
  «Verbindung trennen» in der Erweiterung selbst vergisst die Kopplung nur im Browser und widerruft sie in Auditus nicht; bei einem
  verlorenen PC trennst du also immer in Auditus. Ein getrennter Browser bleibt als «Getrennt» in der Liste, bis du ihn dort mit dem
  Papierkorb-Symbol entfernst (die Karte fragt vorher nach); ein aktiver Browser lässt sich so nicht entfernen, nur trennen.
  Wer den PC hat, bekommt von Auditus nie Klartext, aber Verschlüsseltes; hast du ein
  schwaches Tresor-Passwort gewählt, ändere zusätzlich die Passwörter der wichtigen Dienste.
- **Tresor-Passwort ändern:** in der Erweiterung; nur der Schlüssel wird neu eingepackt, die Anmeldungen bleiben.
- **Eine Anmeldung löschen:** in der Erweiterung, bei der Anmeldung (zweimal klicken zum Bestätigen).

## Angenommene Risiken in einfachen Worten

- Ein **bösartiger Auditus-Server** (oder wer ihn übernimmt) kann Klartext nicht lesen, aber er kann einen **älteren Stand** des Tresors
  zurückgeben (ein altes Passwort oder eine alte Login-Adresse). Das wird bewusst hingenommen (Entscheid im Design). Wer das Geräte-Token
  hat, kann den Tresor zerstören und das Tresor-Passwort offline raten; deshalb ist ein langes Tresor-Passwort wichtig.
- Eine **verseuchte Login-Seite eines Dienstes**, ein **übernommener Browser oder Browser-Profil** oder ein Schadprogramm auf deinem
  PC liegen ausserhalb dessen, was ein Passwortmanager schützen kann. Das gilt für jeden Passwortmanager.
- Eine **manipulierte Auditus-Seite** (zum Beispiel nach einem Fehler, der fremdes Skript einschleust) könnte dich bei einem Klick auf
  eine Seite des Dienstes leiten und dort einmal ausfüllen lassen, aber nur auf der gespeicherten Login-Adresse, und sie liest das
  Ausgefüllte nicht (Einzelheiten im technischen Teil unten).
- **Das Koppeln braucht keine Anmeldung.** Die Prüfung auf die Herkunft «Browser-Erweiterung» hält Webseiten fern, aber kein Programm
  ausserhalb eines Browsers: Es kann jede Herkunft angeben. Wer Auditus erreicht, kann den Code darum nicht erraten (40 Bit, höchstens
  fünf Versuche), aber mit fünf falschen Eingaben einen wartenden Code verbrauchen; du erzeugst dann einen neuen. Im Internet-Betrieb
  bremst Auditus zu viele Anfragen einer Adresse (429), und auf deinem Internet-Server lässt die Adressliste von Caddy ohnehin nur
  deine eigenen Adressen zu Auditus durch.
- Host-Freigaben des Browsers bleiben nach dem Trennen und nach dem Löschen einer Anmeldung bestehen; du entziehst sie in den
  Einstellungen der Erweiterung.
- Der Tresor hat **noch keinen Blick von aussen** erhalten. Vor wirklich wichtigen Passwörtern ist eine externe Prüfung offen (Owner-Entscheid
  noch nicht gefallen).

## Abnahme

Die Abnahme im echten Browser (Laden, Koppeln, PBKDF2-Dauer, Ausfüllen, gesperrter Klick, Trennen) hat noch nicht stattgefunden. Ihre
Ergebnisse trägt eine spätere Sitzung hier unter «Abnahme <Datum>» ein, aus deinen Notizen. Bis dahin gilt der Abschnitt «Offen für
die Abnahme» am Ende dieses Dokuments.

## Technischer Vertrag: ein Knopf zwischen Auditus-Seite und Erweiterung (Owner-Entscheid 2026-12-07)

Es gibt keinen eigenen Schlüssel-Knopf. Der vorhandene "Öffnen"-Link einer Notiz trägt zusätzlich das Attribut
`data-auditus-vault-service="<Dienstschlüssel>"` (einer der 17 Schlüssel aus `vault-service-keys.ts`). Mehr braucht die Seite nicht:
die Adresse nimmt die Erweiterung aus dem `href` des Links.

| Schritt | Wer | Was |
|---|---|---|
| 1 | Seite | `<a href="https://…" target="_blank" rel="noopener noreferrer" data-auditus-vault-service="instagram">` |
| 2 | Content-Script | Nur echter Klick (`isTrusted`), linke Taste, ohne Zusatztaste, nur `<a>` mit `https://`-Adresse: Klick anhalten, `{ type: 'open-entry', serviceKey, url }` senden |
| 3 | Service Worker | Öffnet den Link nur selbst, wenn alles gilt: Tresor entsperrt, Eintrag für den Dienst entschlüsselt, Ursprung der Adresse steht genau in den Seiten des Eintrags (`siteOrigins`), Host-Freigabe für den Login-Host vorhanden, Entscheid innert 1,5 s |
| 4 | Service Worker | Antwort `{ handled: true }`: neuer Tab, wartendes Ausfüllen für 60 s. Sonst `{ handled: false }` |
| 5 | Content-Script | Bei allem ausser `handled: true` (auch ohne Antwort nach 3,5 s): den angehaltenen Klick einmal nachholen, der Link öffnet wie bisher |

Regeln beim Ausfüllen im geöffneten Tab:

- Nur das oberste Fenster, nur der genaue Login-Ursprung des Eintrags, an das Dokument gebunden (`documentId`).
- Das erste Ausfüllen geschieht nur auf dem genauen Pfad der gespeicherten Login-Adresse (zum Beispiel `/accounts/login/`; Abfrage
  und Anker zählen nicht). Der geöffnete Link stammt aus einer Notiz, sein Pfad gilt deshalb nie als Anmeldeseite: Auf jeder anderen
  Seite des Login-Ursprungs wird gar nichts eingeschleust, auch kein Probelauf. Leitet der Dienst selbst auf seine Anmeldeseite
  weiter, wird dort ausgefüllt.
- Zuerst ein Probelauf ohne Geheimnis; erst wenn er ein Login-Formular findet, wird der Eintrag entschlüsselt und einmal eingesetzt.
  Sperre und Frist werden unmittelbar vor dem Einsetzen noch einmal geprüft.
- Nur der Passwort-Schritt nach einem Benutzernamen-Schritt (zweistufige Anmeldung) darf auf einem anderen Pfad des Login-Ursprungs
  liegen. "Diesen Tab ausfüllen" (Symbol oder Strg+Umschalt+F) ist an keinen Pfad gebunden: Dort entscheidet die Person selbst.
- Meldet sich ein Dienst auf einem anderen Pfad an als gespeichert, füllt der Öffnen-Knopf nicht aus. Dann hilft "Diesen Tab
  ausfüllen" oder die genaue Login-Adresse im Eintrag.
- Navigiert das oberste Fenster zu einem Ursprung ausserhalb der Seiten des Eintrags, endet das Ausfüllen still.
- Nach dem Ausfüllen passiert nichts mehr, auch nicht nach der Rückleitung des Dienstes.
- Gesperrter Tresor: Der Link öffnet wie bisher. Gibt es für den Dienst einen Eintrag, zeigt das Symbol der Erweiterung "!".

Die Seiten eines Eintrags (`siteOrigins`) stehen verschlüsselt im Eintrag, neben der Login-Adresse: genaue `https`-Ursprünge, höchstens
acht, der Login-Ursprung ist immer dabei. Vorgabe ist nur der Login-Ursprung; weitere trägt die Owner-Person in der Erweiterung ein.

Was die Seite damit kann und was nicht: Sie schlägt eine Adresse vor, mehr nicht. Wo ausgefüllt wird (Ursprung und Pfad), bestimmt
allein der entschlüsselte Eintrag. Die Adresse eines Notiz-Links baut der Auditus-Server aus der Nachricht, und die Oberfläche prüft
sie pro Dienst gegen eine Host-Liste (`note-open-link.helper.ts`). Die Erweiterung verlässt sich darauf nicht: Die Adresse entscheidet
nur, welche Seite sich öffnet.

Stand der Oberfläche am 2026-12-08: Der Öffnen-Knopf hat drei Formen. Das Attribut `data-auditus-vault-service` trägt nur der
direkte `https`-Link (`<a target="_blank">`) und erreicht so den Tresor. Nie tragen es der Programm-Link (`tg://`), der Knopf, der die
Adresse erst auf Anfrage holt (`<button>`, Outlook, samt seinem Ersatzlink), und das Briefumschlag-Symbol der Mail. Bei einer
bestätigten Dienst-Mail (`serviceAuthenticity` `Verified`) ist der Hauptlink die feste Einstiegsseite des Dienstes (`serviceEntryUrl`
der Notiz, nur `https`; die Oberfläche prüft den Host zusätzlich pro Dienst gegen `SERVICE_ENTRY_HOSTS`) und trägt das Attribut mit
dem Dienstschlüssel. Sein Text sagt es ehrlich: «{Dienst} öffnen (die Seite des Dienstes, nicht die Mail)». Seit 2026-12-13 ist
der Hauptlink bei einem bestätigten Sicherheits-Absender die feste Sicherheitsseite (`serviceEntryIsSecurityPage`, Host gegen
`SERVICE_SECURITY_HOSTS` geprüft), Text «Sicherheitsseite von {Dienst} öffnen (feste Seite des Dienstes, nicht die Mail)»; er trägt das
Attribut ebenfalls, ausgefüllt wird aber nur, wenn die Sicherheitsseite auf einer gespeicherten Adresse der Anmeldung liegt (sonst
öffnet sie ungefüllt und der Dienst fragt selbst nach der Anmeldung). Die Mail selbst öffnet
das kleine Briefumschlag-Symbol daneben, mit dem Text, den die Mail sonst hat («Im Original öffnen (Outlook markiert die Mail dann als
gelesen)», «In Gmail suchen (Gmail zeigt die Mail als Suchtreffer)» oder «Postfach öffnen (nur die Startseite, nicht die Mail)»).
Eine unbestätigte Dienst-Mail (die Absender-Domain nennt einen Dienst, kein Urteil hat es bestätigt oder widerlegt) öffnet mit dem
Hauptlink die Mail; seit 2026-12-13 bietet sie daneben einen kleinen zweiten Link auf die feste Startseite des Dienstes aus der
Tabelle (`unconfirmedServiceEntryUrl`, Host gegen `SERVICE_ENTRY_HOSTS` geprüft), Text «{Dienst} öffnen (Startseite; Absender nicht
bestätigt)». Dieser Link trägt das Attribut nie, wird also nie ausgefüllt. Eine als Fälschung erkannte Dienst-Mail (`Failed`) hat gar
keinen Öffnen-Link, nur die Warnung. Bei Chat-Notizen
trägt der direkte Link den Schlüssel der Plattform (`slack`, `mastodon`, `misskey`, `hackernews`, `discourse`). Dass Server,
Erweiterung und Oberfläche dieselben Schlüssel, Zahlen und Hosts führen, sichern die Spiegel-Tests `VaultMirrorTests`.

Ehrlich zu den Grenzen ("echter Klick"):

- "Echt" heisst für den Browser: irgendein Klick oder die Eingabetaste auf irgendeinem Link mit dem Attribut. Eine manipulierte
  Auditus-Seite (zum Beispiel nach einem Fehler, der fremdes Skript einschleust) kann einen unsichtbaren Link über die Seite legen.
  Jeder Klick der Person kann dann eine von der Seite gewählte Adresse auf einer Seite des Dienstes öffnen und das wartende
  Ausfüllen starten. Das erste Ausfüllen geschieht trotzdem nur auf der gespeicherten Login-Adresse (der Passwort-Schritt einer
  zweistufigen Anmeldung auf dem Login-Ursprung, siehe oben); die Seite liest das Ausgefüllte nicht und wählt weder Ursprung noch
  Pfad.
- Die Seite erfährt pro Klick ein Bit und die Dauer: ob die Erweiterung den Link selbst geöffnet hat. Daraus lässt sich ablesen, ob
  der Tresor offen ist und ob es für (Dienst, Ursprung) einen Eintrag gibt.
- Ein Klick, den die Erweiterung übernimmt, zählt als Benutzung und verlängert die Zeit bis zur automatischen Sperre.
- Bei gesperrtem Tresor fragt die Erweiterung pro Klick einmal bei Auditus nach, ob es für den Dienst einen Eintrag gibt (für das "!").

Automatische Sperre: Neben dem Wecker (Alarm) steht beim Schlüssel ein Ablaufzeitpunkt. Er wird bei jedem Lesen geprüft, der
Schlüssel wird also auch dann nicht mehr benutzt, wenn der Wecker ausbleibt. Lässt sich der Wecker nicht stellen, bleibt der Tresor
gesperrt. Nach dem Lesen des Tresors, nach dem Reservieren eines Eintrags und vor jedem aufgelisteten Eintrag wird der Schlüssel
neu gelesen; ist er inzwischen weg oder ein anderer, wird nichts entschlüsselt, gespeichert oder aufgelistet. (Nach einem
Passwortwechsel wird bewusst mit dem neuen Schlüssel wieder entsperrt.) Jede Anfrage an Auditus endet nach 15 Sekunden.

Weitere Regeln seit der Sicherheitsprüfung:

- Falsches Tresor-Passwort: Versuche laufen einzeln nacheinander. Ab dem fünften falschen Passwort in Folge ist das Entsperren
  gesperrt, zuerst eine Minute, mit jedem weiteren falschen Passwort doppelt so lange, höchstens eine Stunde. Nur das richtige
  Passwort setzt den Zähler zurück. Der Zähler liegt im lokalen Speicher der Erweiterung (eine Sperre oder ein Neustart des
  Browsers leert den Sitzungsspeicher und würde ihn sonst zurücksetzen). Wer den lokalen Speicher der Erweiterung schreiben kann,
  kann den Zähler löschen; ein Server, der den gewickelten Schlüssel tauscht, kann die Person über die Bremse bis zu einer Stunde
  aussperren.
- Ein gespeichertes Passwort bleibt bei seiner Login-Adresse und seinen Seiten: Wer eines von beiden ändert, gibt das Passwort neu
  ein. Ein leeres Passwortfeld behält das gespeicherte nur, wenn beides gleich bleibt.
- Ein Formular, dessen eigene Adresse (`action`) oder dessen Absende-Knopf (`formaction`) auf einen anderen Ursprung zeigt, wird nicht
  ausgefüllt, auch nicht im Probelauf. Eine `javascript:`-Adresse zählt als anderer Ursprung. Nicht erfasst: Seiten, die das
  Formular per Skript an einen anderen Ort senden; Ziele auf demselben Ursprung, die Eingaben veröffentlichen (etwa ein Such- oder
  Kommentar-Endpunkt); ein Passwortfeld ganz ohne Formular (ohne Skript sendet es nichts ab). Nebenwirkung: Ein echtes
  Login-Formular, das an einen anderen Ursprung desselben Dienstes sendet, wird nicht ausgefüllt, und das wartende Ausfüllen endet
  still.
- Längen sind fest: Salt 16, Nonce 12, gewickelter Schlüssel 48 Bytes, Chiffrat eines Eintrags 17 bis 4096 Bytes. Ein Tresor mit
  anderen Schlüssel-Längen gilt als Server-Fehler. Ein Eintrag mit anderen Längen bleibt sichtbar ("nicht lesbar") und lässt sich
  ersetzen oder löschen. Gesendet wird nie etwas mit anderen Längen. Eine Anmeldung, die zu gross für einen Eintrag ist, wird
  abgelehnt, bevor bei Auditus ein Platz reserviert wird. Nicht begrenzt: Anzahl der Einträge und Gesamtgrösse einer Antwort.
- Liegen für einen Dienst zwei Einträge vor, wird nicht gespeichert, bis einer gelöscht ist. Gelesen wird weiter der erste.

Was die Erweiterung dem Server glauben muss (angenommene Risiken):

- Einen älteren Stand erkennt sie nicht. Liefert der Server einen früheren Eintrag (altes Passwort, alte Login-Adresse, alte Seiten)
  oder zwei Einträge für denselben Dienst, entschlüsseln beide gültig; es gilt der erste. Das Design nimmt den Rückfall auf einen
  älteren Gesamtstand hin; für einzelne Einträge gilt dasselbe.
- Das Geräte-Token darf nicht nur lesen, sondern auch den gewickelten Schlüssel und Einträge überschreiben und löschen. Es liegt in
  `chrome.storage.local`; dieser Speicher ist laut Chrome-Dokumentation standardmässig auch für Content-Scripts der Erweiterung
  sichtbar. Die Erweiterung schliesst ihn deshalb bei jedem Start des Service Workers für alles ausser ihren eigenen Seiten
  (`setAccessLevel` mit `TRUSTED_CONTEXTS`); ob das im Browser greift, zeigt die Abnahme. **Firefox kennt `setAccessLevel` nicht**:
  dort bleibt das Token für das eigene Content-Script der Erweiterung lesbar (die Webseite selbst kommt nicht heran). Wer das Token hat, bekommt nur
  Verschlüsseltes, kann den Tresor aber zerstören und das Tresor-Passwort offline raten.
- Host-Freigaben bleiben nach "Verbindung trennen" und nach dem Löschen einer Anmeldung bestehen; die Person entzieht sie in den
  Einstellungen der Erweiterung. Eine Freigabe gilt für alle Ports des Hosts.
- Lokaler Betrieb: Auditus leitet `http://localhost` bei jedem Aufruf (308, nicht gespeichert) auf seine eigene Adresse `http://127.0.0.1:5080` weiter. Die
  Erweiterung folgt keiner Weiterleitung; eine früher mit `http://localhost` gekoppelte Erweiterung erreicht Auditus deshalb nicht
  mehr (Netzwerkfehler) und erkennt die Auditus-Seite nicht mehr. Abhilfe: in der Erweiterung «Verbindung trennen», in Auditus einen
  neuen Code erstellen und mit `http://127.0.0.1:5080` neu koppeln; den alten Eintrag unter «Gekoppelte Browser» widerrufen. Nur wenn
  Auditus selbst unter dem Namen `localhost` lauscht (Einstellung `urls`), wird nichts weitergeleitet.
- Lokaler Betrieb über `http://localhost` oder `http://127.0.0.1`: Übernimmt ein anderes Programm auf diesem Computer den Port von
  Auditus, erhält es das Geräte-Token und gilt für die Erweiterung als Auditus-Seite. Es bekommt damit Verschlüsseltes und kann Links
  vorschlagen, aber keine Anmeldung lesen.

Für die Abnahme (E3) zusätzlich offen:

- Der nachgeholte Klick ist nicht vertrauenswürdig (`isTrusted` ist falsch). Ob Chrome und Edge den Link dann noch in einem neuen Tab
  öffnen, hängt an der Nutzeraktivierung des echten Klicks (rund fünf Sekunden) und wurde ohne Browser nicht geprüft.
- Ob `scripting.executeScript` sofort endet, wenn das Dokument während des Probelaufs wegnavigiert. Sonst wartet das nächste
  Dokument bis zu acht Sekunden auf sein Ausfüllen.
- Anmeldeformulare, die eine Seite ohne Navigation einblendet (nur Verlaufseintrag), löst kein neues Dokument aus. Dort greift nur
  "Diesen Tab ausfüllen" (Symbol oder Strg+Umschalt+F).

## Geprüfte Fakten (Stand 2026-12-07)

Geprüft mit `curl` (Weiterleitungen) und durch Lesen der Chrome-Dokumentation im Rohtext (`….md.txt`) sowie des Chromium-Quelltexts.
Kein Browser war beteiligt. Was nur ein echter Browser zeigen kann, steht am Ende unter "Offen für die Abnahme".

### Login-Adressen und Weiterleitungen (nur HTTP)

Nur HTTP; JavaScript-Weiterleitungen prüft der Owner (E3).

| Start-Adresse | `Location`-Sprünge | End-Adresse | Status | End-Origin |
|---|---|---|---|---|
| `https://instagram.com/accounts/login/` | 301 → `https://www.instagram.com/accounts/login/` | `https://www.instagram.com/accounts/login/` | 200 | `https://www.instagram.com` |
| `https://www.instagram.com/accounts/login/` | keine | dieselbe | 200 | `https://www.instagram.com` |
| `https://discord.com/login` | keine | dieselbe | 200 | `https://discord.com` |
| `https://slack.com/signin` | keine | dieselbe | 403 | nicht prüfbar mit curl |
| `https://mastodon.social/auth/sign_in` | keine | dieselbe | 200 | `https://mastodon.social` |
| `https://news.ycombinator.com/login` | keine | dieselbe | 200 | `https://news.ycombinator.com` |
| `https://github.com/login` | keine | dieselbe | 200 | `https://github.com` |

Folgen für die Voreinstellungen der Erweiterung (`LOGIN_PRESETS`):

- Voreinstellung erhalten: `instagram` (`https://www.instagram.com/accounts/login/`, die Adresse ohne `www` leitet dorthin um),
  `discord` (`https://discord.com/login`), `hackernews` (`https://news.ycombinator.com/login`), `github` (`https://github.com/login`).
- Keine Voreinstellung: `slack` (curl bekommt 403, und die Anmeldung läuft ohnehin auf der Adresse des eigenen Workspace),
  `mastodon` (jeder Server hat seine eigene Adresse; `mastodon.social` war nur ein Beispiel) und alle übrigen Dienste (nicht geprüft).

### Chrome-Schnittstellen, auf die sich die Erweiterung stützt

Quelle ist jeweils die Seite unter `https://developer.chrome.com/docs/extensions/…`, gelesen am 2026-12-07.

| # | Annahme | Ergebnis | Beleg (wörtlich) |
|---|---|---|---|
| F1 | `scripting.executeScript` nimmt `documentIds` (Chrome 106+), nicht zusammen mit `frameIds` | bestätigt | `reference/api/scripting`: "documentIds string[] optional, Chrome 106+ … The IDs of specific documentIds to inject into. This must not be set if `frameIds` is set." und "You cannot specify both the `"frameIds"` and `"allFrames"` properties." Zur Kombination `documentIds` + `allFrames` sagt die Seite nichts; die Erweiterung setzt `allFrames` nie. |
| F2 | `webNavigation.onCommitted` / `onDOMContentLoaded` liefern `documentId` und `frameId` | bestätigt | `reference/api/webNavigation`: "documentId … Chrome 106+ … A UUID of the document loaded." und "frameId … 0 indicates the navigation happens in the tab content window; a positive value indicates navigation in a subframe." |
| F3 | `scripting.registerContentScripts`: `persistAcrossSessions` Standard true; `matches` nur mit erteilter Host-Freigabe; `runAt` | teilweise bestätigt | `reference/api/scripting`: "Specifies if this content script will persist into future sessions. The default is true." und "The preferred and default value is `document_idle`." und "allFrames … Defaults to false, meaning that only the top frame is matched." `develop/concepts/content-scripts`: "To inject a content script programmatically, your extension needs host permissions for the page it's trying to inject scripts into." **Nicht gefunden:** ein Satz, dass eine zur Laufzeit erteilte optionale Host-Freigabe für `registerContentScripts` genügt. Das entscheidet Abnahme-Prüfung 2. Die Erweiterung registriert mit `document_idle`. |
| F4 | `storage.session` ist für Content-Scripts nicht sichtbar, solange `setAccessLevel` dafür nie aufgerufen wird (die Erweiterung ruft es nur für `storage.local` auf, mit `TRUSTED_CONTEXTS`) | bestätigt | `reference/api/storage`: "Session storage holds data in memory while an extension is loaded. The storage is cleared if the extension is disabled, reloaded, updated, and when the browser restarts. By default, it's not exposed to content scripts, but this behavior can be changed by calling `browser.storage.session.setAccessLevel()`." |
| F5 | `alarms.create` mit `delayInMinutes` ≥ 0,5 (Chrome 120+) | in dieser Form nicht gefunden, ohne Folgen | `reference/api/alarms` nennt heute eine andere Grenze: "Chrome limits alarms to at most once every second but may delay them an arbitrary amount more." Die Erweiterung braucht nur 15 Minuten, das liegt über jeder genannten Grenze. |
| F6 | `runtime.MessageSender` hat `origin` (Chrome 80+), `frameId`, `tab`, `url`, `id` | bestätigt | `reference/api/runtime`: "origin string optional, Chrome 80+ … The origin of the page or frame that opened the connection." "frameId … 0 for top-level frames, positive for child frames. This will only be set when `tab` is set." "id … The ID of the extension that opened the connection, if any." "tab … will only be present when the connection was opened from a tab (including content scripts)". "url … The URL of the page or frame that opened the connection." |
| F7 | `idle.onStateChanged` meldet `"locked"` | bestätigt | `reference/api/idle`: "Fired when the system changes to an active, idle or locked state. The event fires with "locked" if the screen is locked or the screensaver activates, "idle" if the system is unlocked and the user has not generated any input for a specified number of seconds, and "active" when the user generates input on an idle system." Der Standard für "idle" sind 60 Sekunden ("The default interval is 60 seconds."); die Erweiterung stellt das Intervall deshalb auf die Sperrzeit von 15 Minuten. |
| F8 | `action.setBadgeText` / `setTitle` nehmen `tabId` | bestätigt | `reference/api/action`: "tabId … Limits the change to when a particular tab is selected. Automatically resets when the tab is closed." |
| F9 | `permissions.request` nur aus einer Nutzeraktion; Host-Muster müssen in `optional_host_permissions` stehen | bestätigt | `reference/api/permissions`: "Permissions must be requested from inside a user gesture, like a button's click handler." und "If you want to request hosts that you only discover at runtime, include `"https://*/*"` in your extension's `optional_host_permissions` field. This lets you specify any origin in `Permissions.origins` as long as it has a matching scheme." |
| F10 | Mit Host-Freigabe unterliegt der `fetch` der Erweiterung für diesen Host nicht CORS | bestätigt | `develop/concepts/network-requests`: "Extension origins aren't so limited. A script executing in an extension service worker or foreground tab can talk to remote servers outside of its origin, as long as the extension requests host permissions." und "If the extension attempts to request content from a security origin other than its own, … this will be treated as a cross-origin request unless the extension has host permissions." Dazu der Quelltext unter F11. |
| F11a | Ein `fetch` des Service Workers mit POST/PUT/DELETE trägt `Origin: chrome-extension://<id>` | Doku: nicht gefunden. Chromium-Quelltext: bestätigt | siehe unten |
| F11b | Vor einer solchen Anfrage kommt kein CORS-Preflight (`OPTIONS`) | Doku: nicht gefunden. Chromium-Quelltext: bestätigt | siehe unten |

Zu den Match-Mustern (für `hostPattern`): `develop/concepts/match-patterns`: "Match patterns match all ports unless an explicit
port is specified." Ein Muster ohne Port gilt also für jeden Port des Hosts. Die Erweiterung vergleicht deshalb bei jeder Nachricht
der Auditus-Seite zusätzlich den vollständigen Origin samt Port.

### F11 im Chromium-Quelltext

Die Chrome-Dokumentation sagt zu `Origin`, Preflight und `Sec-Fetch-Site` bei Anfragen einer Erweiterung nichts. Gelesen wurde
deshalb der Chromium-Quelltext, Stand `main` bei Commit `a357d31e` (2026-12-07), und zur Kontrolle derselbe Code im Stand der
Mindestversion Chrome 120 (Tag `120.0.6099.109`).

- **Host-Freigabe → Erlaubnisliste.** `extensions/common/cors_util.cc`, Zeilen 73–80: `CreateCorsOriginAccessAllowList` füllt die
  Liste aus `extension.permissions_data()->GetEffectiveHostPermissions()`. `extensions/browser/url_loader_factory_manager.cc`,
  Zeilen 109–125: für Erweiterungsprozesse und ihren Service Worker gilt `params->unsafe_non_webby_initiator = true`, mit dem
  Kommentar "This will allow CORS and ORB implementations to consult `OriginAccessList` for extension-origin-specific permissions."
- **Kein CORS-Kennzeichen, also kein Preflight (F10, F11b).** `services/network/cors/cors_url_loader.cc`, Zeilen 1566–1592:
  `SetCorsFlagIfNeeded` kehrt zurück, ohne `fetch_cors_flag_` zu setzen, wenn `HasSpecialAccessToDestination()` gilt, und das gilt
  bei `OriginAccessList::AccessState::kAllowed`. Zeilen 1305–1311: `CheckPreflightRequired` liefert
  `needs_preflight.has_value() && fetch_cors_flag_`. Ohne Kennzeichen gibt es keinen Preflight, auch nicht wegen der Kopfzeilen
  `Authorization` und `X-Auditus-Request` oder des JSON-Körpers.
- **`Origin` bei Schreibzugriffen (F11a).** Dieselbe Datei, Zeilen 1198–1254: `ShouldIncludeOriginHeader` liefert true, wenn die
  Methode weder `GET` noch `HEAD` ist; `MaybeSetOriginHeader` setzt dann `request_.request_initiator->Serialize()`, bei einem
  Service Worker der Erweiterung also `chrome-extension://<id>`.
- **Chrome 120:** dieselbe Logik in `cors_url_loader.cc` (Tag `120.0.6099.109`), Zeilen 817–835 (`Origin`), 859–863 (Preflight) und
  1188–1213 (Kennzeichen).

Zwei Folgen für den Server (Aufgabe A4) und die Abnahme:

1. Ein **GET** der Erweiterung trägt **kein** `Origin`. Der Server darf `Origin` auf `GET /api/vault/device/vault` nicht verlangen,
   sondern nur prüfen, wenn die Kopfzeile da ist (so plant es V6).
2. `Sec-Fetch-Site` ist bei diesen Anfragen voraussichtlich `none`: `services/network/sec_header_helpers.cc`, Zeilen 117–135
   ("Privileged requests initiated from a "non-webby" context will send `Sec-Fetch-Site: None` while unprivileged ones will send
   `Sec-Fetch-Site: cross-site`."); in Chrome 120 Zeilen 92–101.

### Offen für die Abnahme (E3)

Quelltext ist kein laufender Browser. Diese Punkte zeigt erst die Abnahme:

- Die echten Kopfzeilen `Origin` und `Sec-Fetch-Site` von `POST /api/vault/device/pair` und `GET /api/vault/device/vault`, und dass
  kein `OPTIONS` erscheint (Prüfung 3).
- Lokaler Betrieb (`http://127.0.0.1` oder `http://localhost`): In Chrome 120 kann zusätzlich ein Preflight wegen "Private Network
  Access" entstehen (`cors_url_loader.cc`, Tag `120.0.6099.109`, Zeilen 861–864), neuere Versionen kennen dafür die Freigabe
  "Local Network Access". Ob das eine Anfrage der Erweiterung an die eigene Maschine betrifft, wurde nicht geprüft.
- Die Registrierung des Content-Scripts mit einer zur Laufzeit erteilten Host-Freigabe (Prüfung 2).
- Die Dauer von PBKDF2 mit 1 000 000 Runden in Chrome (Prüfung 1).
- JavaScript-Weiterleitungen der Login-Seiten (Prüfung 4).
