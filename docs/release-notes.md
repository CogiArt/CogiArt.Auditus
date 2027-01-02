# Release notes

One dated section per deploy, with a short German summary for the owner (plan
`docs/plans/2026-12-17-cogiart-common-adoption.md`, decision D6). A change the user sees is also told to Dodi; an entry says so.

## Not yet deployed

### 2027-01-02: Neuer Stand der gemeinsamen Bibliothek

- Für dich: in Auditus ändert sich nichts. Neu ist etwas im Haus: Dort kannst du einer verbundenen App erlauben, Angaben aus «Über mich»
  nur dafür zu bekommen, sie vor einem Cloud-Modell durch Kürzel zu ersetzen.
- Dodi: nein, es ändert sich nichts, was der Wissenstext nennt.
- Technical: library pin 3774ceb3, no migration, no new route.

### 2027-01-02: Der Quellcode-Link führt zum laufenden Stand

- Für dich: «Quellcode» in der Fusszeile, im Impressum und auf der Lizenzseite führt zu genau dem Stand, der läuft, statt nur zum Projekt.
- Für dich: die Seite mit den Lizenzen der verwendeten Bausteine rollt auf einem schmalen Handy nicht mehr seitwärts.
- Dodi: nein, es ändert sich nichts, was der Wissenstext nennt.
- Technical: both release builds fill `src/build-info.ts` with version and commit; library pin 0db425aa, no migration, no new route.

### 2027-01-01: Rote und blaue Knöpfe besser lesbar, nur noch eine Bildlaufleiste im Haus

- Für dich: das Rot von «Löschen» und «Abbrechen» ist dunkler und in jedem Farbdesign lesbar, ebenso das Blau der Knöpfe ausserhalb
  der Auditus-Farbe. In dunklen Farbdesigns bleibt ein Menüeintrag unter dem Zeiger lesbar. Im Haus steht neben einer
  langen Seite nur noch eine Bildlaufleiste, und Lizenz, Impressum und Datenschutz lassen sich bis ans Ende lesen. Auf dem Handy
  bekommt das Eingabefeld eine eigene Zeile.
- Dodi: nein, es ändert sich nichts, was der Wissenstext nennt.
- Technical: library pin c130f42c, no migration, no new route.

### 2027-01-01: Auch Mail und Chat gehen nur mit Kürzeln an ein Cloud-Modell

- Für dich: schreibt ein Cloud-Modell deine Notizen oder prüft es Massenmails vor, bekommt es Kürzel statt Namen, Mail-Adressen,
  Telefonnummern, Strassen, IBAN und AHV-Nummern. Auditus setzt die echten Angaben danach selbst wieder ein. Steht in
  einer Notiz «[…]», hat das Modell etwas erfunden; dann hilft das Original. Ein lokales Modell arbeitet wie bisher. Ein Name, der
  nur im Text einer Nachricht vorkommt und den Auditus nicht kennt, bleibt lesbar. Die Texte in den Einstellungen und im
  Datenschutz sagen das jetzt so.
- Dodi: ja, die Wissenstexte zur Ersetzung und dazu, was an das Modell geht.
- Technical: new token kind `ADDR`, also for the assistant and external AI tools; AHV numbers are found in every spelling; both
  system texts are checked before a request leaves; no migration, no new route, no setting. IBANs are searched overlapping, phone
  numbers may be grouped by dots, a name joined by a hyphen counts as a name, a tool call with a code in another form is refused,
  and a host name such as `ai.` (dot at the end) is not local.

### 2027-01-01: Neuer Stand der gemeinsamen Bibliothek (Vor- und Nachname in «Über mich»)

- Für dich: in Auditus nichts Sichtbares.
- Dodi: nein, es ändert sich nichts, was der Wissenstext nennt.
- Technical: library pin 3357a8cd, no migration, no new route.

### 2027-01-01: Neuer Stand der gemeinsamen Bibliothek (Über mich, verbundene Apps)

- Für dich: in Auditus nichts Sichtbares.
- Dodi: nein, es ändert sich nichts, was der Wissenstext nennt.
- Technical: library pin 9d38c006, no migration, no new route.

### 2027-01-01: Neuer Stand der gemeinsamen Bibliothek (Abmelden)

- Für dich: nichts Sichtbares.
- Dodi: nein, es ändert sich nichts, was der Wissenstext nennt.
- Technical: library pin e40ace09, no migration, no new route.

### 2027-01-01: Neu laden nach einem Update fragt nur noch, wenn wirklich etwas verloren ginge

- Für dich: läuft gerade eine Aufnahme, ein Gespräch, eine gesprochene Antwort oder eine eigene Anfrage, wird vor dem Neuladen
  gefragt. Felder, die die App selbst gefüllt hat, lösen keine Frage mehr aus.
- Dodi: nein, die beschriebene Bedienung ändert sich nicht.
- Technical: library pin d0d2262c, no migration, no new route.

### 2027-01-01: Abmelden wartet nicht ewig, unsichtbare Aufnahmen enden

- Für dich: verschwindet die Leiste, während das Mikrofon offen ist, endet die Aufnahme nach rund einer Sekunde; der Text bleibt
  ungesendet im Feld. Die Leertaste startet in einer unsichtbaren Leiste nichts. Das Abmelden hängt nicht mehr, wenn der Server
  nicht antwortet.
- Dodi: nein, die beschriebene Bedienung bei sichtbarer Leiste gilt unverändert.
- Technical: library pin 81ccbb23, no migration, no new route.

### 2026-12-31: Neuer Stand der gemeinsamen Bibliothek

- Für dich: nichts Sichtbares.
- Dodi: nein, es ändert sich nichts, was der Wissenstext nennt.
- Technical: library pin c7395166, no migration, no new route.

### 2026-12-31: Ein Wort für den Zugangsschlüssel in allen Sprachen

- Für dich: was auf Deutsch «Zugangsschlüssel» heisst, heisst jetzt auch auf Englisch («access key»), Französisch («clé
  d'autorisation») und Italienisch («chiave di accesso») überall gleich. Das deutsche Wort bleibt.
- Dodi: ja, der Wissenstext zu den KI-Werkzeugen nennt die Wörter aller vier Sprachen.
- Technical: library pin 4aade5fd, texts only, no migration, no new route.

### 2026-12-31: Sprachdienst bleibt, ein Name für den Gesprächsknopf

- Für dich: änderst du auf einer länger offenen Seite die Stimme oder eine Einstellung zur Spracheingabe, bleibt der inzwischen
  gewählte Sprachdienst bestehen. Der Knopf der Leiste für das Gespräch heisst jetzt immer «Gespräch ein- oder ausblenden».
- Dodi: ja, der Wissenstext zur Leiste nennt den neuen Namen.
- Technical: library pin 81db9c3c, no migration, no new route.

### 2026-12-31: Wichtige Ereignisse bei den Anmeldungen

- Für dich: «Profil», «Sicherheit: Anmeldungen» zeigt über allen Einträgen «Wichtige Ereignisse»: die neusten 50 gelungenen
  Anmeldungen und Änderungen (Wege zur Anmeldung, verbundene Apps, wohin Daten gehen). Die Liste steht in einem Feld zum
  Scrollen; darunter folgen wie bisher «Alle Einträge», Seite für Seite.
- Dodi: ja, der Wissenstext zur Anmeldung nennt es.
- Technical: `GET /api/session/events` also answers `important`; `items`, `totalCount`, `page` and `pageSize` are unchanged.
  No migration.

### 2026-12-31: Lesbare Farben

- Für dich: rote Hinweise, das ruhige Grau und kleine Schrift auf getönten Karten sind in allen Farbschemen gut lesbar, und der
  Pfeil in den Auswahlfeldern ist überall sichtbar.
- Dodi: nein.
- Technical: colour values and styles only; the contrast guard covers them.

### 2026-12-31: Neuere gemeinsame Bibliothek

- Für dich: auf der Karte «Zugriff für KI-Werkzeuge» steht jetzt auch «Zugangsschlüssel» statt «Token», zum Beispiel am Knopf.
  Rote Schrift ist in den dunklen Farbschemen gut lesbar, und eine überfahrene Seitenzahl bleibt dort lesbar. Kleine Schrift auf getöntem Grund in Karten der gemeinsamen Bibliothek
  ist in allen Farbschemen gut lesbar.
- Dodi: nein, die Wissenstexte nennen die Zugangsschlüssel schon so.
- Technical: library pin 23e705ed, no migration; the library's daily count of model calls stays off.

### 2026-12-31: Einfachere Wörter in den deutschen Texten

- Für dich: die deutschen Texte sprechen einfacher. «Token-Budget» und «Tageslimit» heissen jetzt «KI-Tagesbudget» (die Zahl
  zählt weiter in Tokens), die Schlüssel für KI-Werkzeuge und den Bot heissen «Zugangsschlüssel» und «Bot-Schlüssel»,
  «Klacks.Stt» heisst «Sprachdienst», «Instanz» heisst «Server» oder «Installation», «Thread» heisst «Antwortverlauf»,
  «App-Code» heisst «Code aus der Authenticator-App», dazu «Übersicht», «Symbol» und «Kennung». Ein paar Fachangaben in
  Klammern und Dateinamen sind weg. Namen, die du auf fremden Seiten wörtlich suchst (z. B. «User OAuth Token»), bleiben.
- Für dich: die Texte zur Sprache sagen in allen vier Sprachen nicht mehr, der Sprachdienst müsse separat installiert werden
  oder laufe auf deinem Computer. Server und Windows-Installation bringen ihn mit; nur beim Start aus dem Quellcode startet
  ihn das Startskript, wenn er eingerichtet ist.
- Für dich: das Farbschema «Klacks» heisst jetzt «Petrol»; die Farben bleiben. In der Anleitung für externe KI-Werkzeuge
  steht «Zugangsschlüssel» statt «Token».
- Dodi: ja, die Wissenstexte und zwei Werkzeugbeschreibungen kennen dieselben Wörter.
- Technical: wording only; no migration, no route change.

### 2026-12-30: Die gemeinsame Bibliothek ist nochmals neuer

- Für dich: nichts Sichtbares.
- Dodi: nein, die Bedienung bleibt gleich.
- Technical: library pin f5c97f9b, no migration.

### 2026-12-30: Wortwahl zur gemeinsamen Anmeldung, lesbare Stimmennamen

- Für dich: wo Auditus die gemeinsame Anmeldung meinte, steht jetzt «gemeinsame Anmeldung» (beim KI-Anbieter «gemeinsame
  Einstellungen») statt «andere App», «verbundene App» oder «die App, über die du dich anmeldest», auch in
  Sicherheitsmeldungen. Die Ja-Karte zum Ändern der Stimme nennt die Stimmen wie die Auswahl, nicht mehr mit ihrer Kennung.
  Ein Apostroph im französischen und italienischen Datenschutzsatz der externen KI-Werkzeuge ist angeglichen.
- Dodi: ja, die Wissenstexte zur gemeinsamen Anmeldung sind entsprechend angepasst.
- Technical: wording and card display only; no migration, no route change.

### 2026-12-30: Eine Adresse führt zu einer Notiz

- Für dich: die Adresse `/notes/<Kennung der Notiz>` öffnet die Liste «Alle» ohne Filter und Suche und springt zur Karte
  dieser Notiz, wie ein Sprung aus dem Überblick. So kann eine andere App eine Notiz verlinken. Gibt es die Notiz nicht (mehr),
  steht da «Diese Notiz gibt es nicht (mehr).». Geändert wird dabei nichts an der Notiz; die Filter der Liste stehen danach
  auf «Alle».
- Dodi: ja, der Wissenstext zur Bedienung der Notizseite nennt es.
- Technical: web app only, no migration, no new route of the API (the list's `focus` parameter).

### 2026-12-30: Die Stimme kommt aus den gemeinsamen Einstellungen

- Für dich: ist Auditus mit der App der gemeinsamen Anmeldung verbunden, liest die dort gewählte Stimme vor (solange dort
  keine gewählt ist, deren Vorgabe). In der Karte «Sprachausgabe» steht statt der Auswahl ein Satz, wo du die Stimme wählst.
  Fragst du Dodi nach einer anderen Stimme, nennt Dodi dir die gemeinsamen Einstellungen; eine offene Ja-Karte und
  «Rückgängig» zur Stimme ändern nichts. Deine in Auditus gewählte Stimme bleibt gespeichert und gilt wieder ohne Verbindung.
  Ist die andere App nicht erreichbar, gilt die zuletzt erhaltene Stimme; nach einem Neustart bis zur ersten Antwort deine.
  Eine Änderung dort wirkt nach bis zu 5 Minuten. Zeigt die Karte die Auswahl trotzdem (der Stand konnte nicht gelesen
  werden), wird eine andere Stimme nicht gespeichert, und die Karte sagt es. Ohne Verbindung ändert sich nichts.
- Dodi: ja, der Wissenstext zur gemeinsamen Anmeldung und die Beschreibung der Stimmen-Aktion nennen es.
- Technical: no migration, no new route. `GET /api/llm/shared` carries `voiceAtHouse`; the action answers carry `voiceAtHouse`
  and the undo route can answer `VoiceChosenInSharedSettings`.

### 2026-12-30: Die gemeinsame Bibliothek ist neuer

- Für dich: die Bibliothek allein ändert an der Bedienung nichts Sichtbares. Ihr neuer Hinweis «Die Stimme wählst du in den
  gemeinsamen Einstellungen» erscheint in Auditus erst mit dem Eintrag «Die Stimme kommt aus den gemeinsamen Einstellungen»
  oben. Zwei kleine Fehler beim Sprechen sind behoben: eine unterbrochene Tonausgabe läuft wieder an, und eine neue Aufnahme
  wird nicht mehr von einer noch öffnenden alten beendet.
- Dodi: nein, die Bedienung bleibt gleich.
- Technical: library pin 73ecfbd7, no migration. The route that marks the notice of an emergency link as seen is taken from
  Auditus' own page only. `GET /api/speech/status` can carry `localRecognition`, `GET /api/speech/settings`
  `cloudModelRecipients`, and `POST /api/speech/transcribe` accepts `localOnly=true`.

### 2026-12-30: In den Einstellungen siehst du, was geändert wurde

- Für dich: in den Einstellungen, Bereich «Abruf», Karte «Protokoll: Änderungen» steht, was der Assistent getan hat, mit altem
  und neuem Wert, Zeitpunkt und Herkunft. Von dem, was auf den Seiten geändert wird, stehen nur der automatische Abruf mit
  seinem Takt, der Überblick und die Sprache der Mitteilungen darin (diese, wenn du die Sprache der Oberfläche wechselst, nicht
  wenn die Karte der Benachrichtigungen sie speichert), nicht das Vorlesen, die Stimme oder das KI-Tagesbudget. 30 Tage, höchstens 500 Einträge. Die Liste zeigt nur an; nach
  einer Änderung lädst du sie mit dem Knopf neu. Sie steht auch in der gemeinsamen Oberfläche.
- Dodi: ja, der Wissenstext zu den Aktionen nennt die Liste.
- Technical: web app only, no migration, no new route (the list of `GET /api/assistant/actions`, the last 30 days, at most 500 entries).

### 2026-12-30: Einige Einstellungen änderst du direkt in der gemeinsamen Oberfläche

- Für dich: automatisch abrufen und Takt, Briefing, Antworten vorlesen und die Ja-Karten dazu gehen dort direkt, ohne ein
  eigenes Fenster. Auch die Sprache der Mitteilungen darf dort gespeichert werden. Das braucht eine Oberfläche, die diese
  Schritte weitergibt; bei Abruf und Briefing sagt die Karte sonst, dass du es auf der eigenen Seite von Auditus änderst.
- Dodi: nein, die Bedienung bleibt gleich.
- Technical: no migration, library pin unchanged. The three settings routes refuse members they do not name (400).
  `PUT /api/speech/settings` is taken from Auditus' own page only. CogiArt.Home has to pass on `PUT /api/settings/polling`,
  `PUT /api/settings/briefing` and `PUT /api/owner-notifications/language`. Saved changes of these three
  are written into the action log (`GET /api/assistant/actions`), with the old and the new value.

### 2026-12-30: Mitteilungen stehen auch im Anmeldeprotokoll

- Für dich: unter «Profil», «Sicherheit: Anmeldungen» steht jede Mitteilung über die Verbindung mit einer anderen App als
  eigene Zeile, ohne Namen und Adresse.
- Dodi: ja, die Wissenstexte zur Anmeldung und zu den Sicherheitsmeldungen nennen die Zeilen.
- Technical: migration `SignInNoticeEvents` (the kind check of `sign_in_event` gets 34 to 40). An older release starts on the migrated
  database and lists these rows as another step; the `Down` of the migration deletes them.

### 2026-12-29: Wie lange das Gespräch bleibt, stellst du an einer Stelle ein

- Für dich: wie lange Nachrichten an den Assistenten gespeichert bleiben (5, 30, 92, 180 oder 365 Tage, ohne Wahl 92), stellst du in
  der App ein, die die Anmeldung macht; Auditus übernimmt es. Ohne eine solche App sind es 92 Tage statt 5. Eine kürzere Zeit
  gilt erst nach einem Tag. Was schon gelöscht ist, kommt nicht zurück. Vor dem Löschen des Gesprächs nennt Auditus die Frist.
- Dodi: ja, die Wissenstexte zum Verlauf und zu den Fristen nennen die gemeinsame Einstellung.
- Technical: library pin 37fe8599, migration `KeptConversationRetention` (one table), route `GET /api/assistant/history/retention`.
  Going back to an older release deletes messages older than 5 days again (`docs/deployment.md`).

### 2026-12-27: Das Gespräch hat den gleichen Kopf wie in den anderen Apps

- Für dich: über dem Gespräch steht jetzt das Ohr mit «Auditus» statt «Assistent»; Papierkorb und Kreuz sind am gleichen Ort. Wer im
  Gespräch hochgescrollt hat, bleibt dort, auch wenn eine neue Zeile kommt. Im Chatfenster einer gemeinsamen Seite schliessen Kreuz
  und Escape auch nach dem Wiederzeigen, und Escape in «Alle Gespräche» schliesst nur die Liste.
- Dodi: nein, die Bedienung bleibt gleich.
- Technical: library pin 036694dc (its rule for Latin script in transcriptions comes along), no migration. The app is ready for a page
  that draws the chat window's card and head once for all apps.

### 2026-12-27: Ratio lässt sich auf dem Server mit einem Befehl verbinden

- Für dich: wer den Server verwaltet, kann Ratio mit `ratio-connect auditus` verbinden. Ratio liest dann mit den elf lesenden Werkzeugen, erkannte
  Namen und Adressen maskiert; im Text oder Betreff können Namen lesbar bleiben. In den Einstellungen steht das Token «Ratio»; dort kannst du es jederzeit widerrufen.
- Dodi: ja, der Wissenstext zu den externen KI-Werkzeugen nennt es.
- Technical: `RELEASE_COMMANDS` names `connections`, `auditus-owner --app-token`; no migration. Steps: `docs/deployment.md`, "Connecting
  Ratio with one command". After a restore external AI tools are off and Ratio needs a new yes. A reset of the owner while another app handles the sign-in keeps the no to an app.

### 2026-12-27: App-Menü am Zeichen oben links, Karten ein oder zwei Spalten breit

- Für dich: die Zeichen der anderen Apps in der Kopfzeile sind weg. Ein Rechtsklick (oder die Menütaste) auf das Zeichen oben links
  oder der Pfeil daneben öffnet das Menü aller Apps. In den Einstellungen ist keine Karte mehr ganz breit ausser «Konten».
- Dodi: ja, der Wissenstext zur Anmeldung über eine andere App nennt das Menü.
- Technical: library pin 16c97547, UI only, no migration.

### 2026-12-27: Gleiches Aussehen wie in den anderen Apps

- Für dich: die Sprechblasen sehen aus wie in den anderen Apps, deine eigenen sind petrol. Das Eingabefeld der Leiste wächst mit dem
  Text (bis sechs Zeilen), Shift+Enter macht eine neue Zeile. Im Chatfenster einer gemeinsamen Seite gibt es «Alle Gespräche».
  Auf der Seite `/bar` führt «Anmelden» auch im gewöhnlichen Browser zur Anmeldung.
- Dodi: ja, der Wissenstext zur Leiste beschreibt das wachsende Feld.
- Technical: UI only, no migration. The bar of the client window `/bar` stays one line.

### 2026-12-26: Nachrichten an den Assistenten werden nach 5 Tagen gelöscht

- Für dich: jede Nachricht im Gespräch mit dem Assistenten wird nach 5 Tagen gelöscht (bisher nach 30 Tagen). Beim ersten Start
  nach dem Update fallen die älteren weg.
- Dodi: ja, die Wissenstexte zum Verlauf und zu den Fristen nennen die neue Frist.
- Technical: `KcConversationRetention.Days` of the library. No migration. The action list keeps 30 days as before.

### 2026-12-25: Das Release bietet die Übergabe der Anmeldung an

- Für dich: nichts ändert sich. Die Übergabe führt nur aus, wer den Server verwaltet.
- Dodi: nein, es gibt keine neue Funktion für dich.
- Technical: `RELEASE_COMMANDS` names `owner-handover`, so `auditus-owner` passes its commands on to this release. It may, because
  this release opens a session with an emergency link; a guard test ties the word to that.

### 2026-12-25: Notfall-Link für die gemeinsame Anmeldung

- Für dich: ist die Anmeldung an eine andere App übergeben und diese nicht erreichbar, kann die Person, die den Server verwaltet, einen
  Link erstellen, der Auditus einmal für höchstens vier Stunden öffnet, mit eingeschränkten Rechten.
- Dodi: ja, der Wissenstext zur Anmeldung beschreibt das.
- Technical: sign-in method `EmergencyLink` (5), log kind `EmergencyLinkCreated` (28), table `emergency_link` (migrations
  `SharedSignIn` and `OwnerMove`). `RELEASE_COMMANDS` names `emergency-link`. `GET /api/session` has `signedInVia`. No page lists the used links.

### 2026-12-25: Befehle zum Koppeln zweier Apps

- Für dich: nichts ändert sich. Die Befehle führt nur aus, wer den Server verwaltet.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: the program handles the library's pairing commands (`docs/deployment.md`, "Pairing with the app that handles the sign-in"),
  `RELEASE_COMMANDS=owner-mark pairing`. In the local mode `AppLink.ReturnOrigin` is the canonical local address. No migration.

### 2026-12-25: Anmeldeseite, Bestätigung und Profil für die gemeinsame Anmeldung

- Für dich: nichts ändert sich, solange die Anmeldung nicht an eine andere App übergeben ist. Danach führt die Anmeldeseite dorthin, und
  Passwort und App-Code änderst du dort.
- Dodi: ja, der Wissenstext zur Anmeldung beschreibt das.
- Technical: `GET /api/session` has `signInAtHouse` and `derivedSession`. The step-up dialog confirms a derived session at the other app
  and handles `house-unreachable`. No migration.

### 2026-12-25: Neuer Nachweis vor Schritten, die etwas nach aussen geben

- Für dich: nichts ändert sich, solange keine gemeinsame Anmeldung verbunden ist.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: a derived session proves itself anew before it switches on an AI provider, a cloud speech model, the AI correction or agrees to
  a cloud service or creates a token for AI tools (`docs/api.md`, "Proof at the other app"). New header value `house-unreachable`. A restricted derived session is not
  confirmed by a passkey. No migration.

### 2026-12-25: Vorbereitung für Sitzungen aus einer gemeinsamen Anmeldung

- Für dich: nichts ändert sich. Eine solche Sitzung gibt es erst, wenn Auditus mit einer App verbunden ist, die die Anmeldung übernimmt;
  diese Verbindung kann noch niemand herstellen.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: new sign-in method `House` (4) with its own way of opening a session (`docs/api.md`, "Derived sessions"). It widens the checks
  `ck_owner_session_auth_method` and `ck_sign_in_event_method`. **With a migration** (`SharedSignIn`) that adds seven tables and widens
  three checks; they stay in the database after a switch back. `auditus-install-release` ends such sessions before it switches to a release that does not know them; copy the script to the
  server again (`docs/deployment.md`, "One server script at a time").
- Technical: Auditus can now be a connected app, for the sign-in only: it takes over no shared settings and keeps no consents for
  cloud speech; a stored cloud choice stays as it is.
- Technical: the sign-in-only side of the library is on (`AppLink.SignInOnlyEnabled`) with its routes under `api/app-link/sign-in/`, except
  in a local network. It adds the tables `app_link_source`, `app_sign_in_session`, `app_sign_in_link_mark`, `app_sign_in_sign_off`,
  `app_sign_in_own_sign_out` and `emergency_link`, and the kind `OwnSessionsKept` (27) widens `ck_sign_in_event_kind`.
  `RELEASE` has the line `derived-sessions 1`.
- Technical: the library's security notices become Telegram security alerts (`docs/api.md`, "Notices of the shared sign-in"). New table
  `owner_security_notice`.
- Technical: `auditus-reset-owner --confirm` and `reset-password.ps1` turn the library's rows of derived sessions into sign-offs, end the
  emergency links and leave the connection to the other app. "Sign out everywhere" ends the emergency links too. `--after-restore`
  ends them, deletes the rows of derived sessions without a sign-off and forgets that the connection was made on this server.

### 2026-12-25: Die Sprechpause gilt erst, wenn der Server sie gespeichert hat

- Für dich: Lehnt der Server eine neue Sprechpause ab, springt der Regler auf den bisherigen Wert zurück. Hältst du Enter oder die
  Leertaste gedrückt, löst das in den Spracheinstellungen nichts mehrfach aus.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: CogiArt.Common raised (`docs/klacks-divergences.md`, pin of 2026-12-25). **With a migration** (`AppTokensAndPairing`) that only adds: columns in
  `mcp_access_token` and `app_link_client`, the table `mcp_app_token_event`. Auditus does not use them, and they stay in the
  database after a switch back. No new setting. A start that the start check refuses no longer writes a key into the key ring; the
  way back after a wrong certificate is shorter (`docs/deployment.md`, "Certificate of the key ring").

### 2026-12-25: Ein wartender Kopplungscode endet mit dem Abmelden

- Für dich: Meldest du dich ab oder änderst du etwas an deiner Anmeldung, gilt ein wartender Kopplungscode nicht mehr. Gekoppelte
  Browser-Erweiterungen bleiben.
- Dodi: ja, die Wissenstexte nennen das.
- Technical: the pairing code is voided with the waiting link codes; the restore cleanup takes the MCP token table lock before the
  owner row lock. No migration.

### 2026-12-25: Zurücksetzen beendet auch die Browser-Erweiterungen

- Für dich: Wer auf dem Server die Anmeldung zurücksetzt, trennt damit auch gekoppelte Browser-Erweiterungen und einen wartenden
  Kopplungscode; koppele danach neu. Ein Zugang für KI-Werkzeuge oder ein Kopplungscode, der während eines Zurücksetzens entsteht, gilt nicht.
- Dodi: ja, die Wissenstexte zur Anmeldung und zur Browser-Erweiterung nennen das.
- Technical: with `own_door_mark = at-house` the reset ends every access and keeps the owner row; with every other value it refuses
  (before: every value refused). A reset takes the MCP token table lock before the owner row lock. An access token and a pairing
  code are stored or handed out only while the asking session still counts. No migration.

### 2026-12-25: Hinweis nach einem abgelaufenen oder abgebrochenen Verknüpfen

**Für dich:** Meldet der Verknüpfungsdialog, dass der Code abgelaufen ist oder das Verknüpfen abgebrochen wurde, steht darunter, wo du auf dem Handy nachsiehst und welches Gerät du entfernst. Schliesst du den Dialog selbst mit «Abbrechen», erscheint der Satz nicht.

**Technical:** one text key `linked-device.failure.check-phone`, shown in the failed phase for `Expired` and `Cancelled`.

### 2026-12-25: Ein abgebrochenes Verknüpfen achtet auf eine verspätete Meldung

- Für dich: Brichst du das Verknüpfen ab, läuft es ab oder löschst du dabei das Konto, kann dein Telefon das Gerät schon verbunden
  haben, bevor Auditus davon erfährt. Auditus wartet jetzt kurz darauf und meldet das Gerät wieder ab. Das Abbrechen erscheint
  weiterhin sofort; das Löschen kann dann einige Sekunden länger dauern. Schau nach einem Abbruch im Zweifel am Telefon unter den
  verknüpften Geräten nach.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: a link that ends without a reported device keeps its helper beside the link until "linked" or "linkFailed"
  (`LinkOutcomeWaitSeconds`, for WhatsApp also `TrailingLinkedWaitSeconds`) and unlinks a device reported then. Deleting the account
  reports the remote logout as done when that unlink is confirmed. Auditus stopping does not wait. An unconfirmed unlink is logged
  by the link id.

### 2026-12-24: Auditus kann die Anmeldung mit Passwort gesperrt halten

- Für dich: nichts ändert sich. Die Sperre ist nirgends eingeschaltet.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: new column `owner_account.own_door_mark` (nullable). While it has a value, every way with password, authenticator code or
  recovery code and every new link code is refused. The release ships `deploy/app.conf` with `RELEASE_COMMANDS=owner-mark`.
  On Linux the API hands the sign-in over at the start when `/etc/auditus/sign-in-at-house` names a move the database does not know as
  done, and does not start when that file is damaged and the own door is open. Migration `OwnerOwnDoorMark`.
  New column `owner_account.move_number` and table `owner_move_used`; the values `EmergencyLink` (5) of the sign-in method and
  `EmergencyLinkCreated` (28) of the sign-in log widen three checks. Nothing writes them yet (migration `OwnerMove`). While the mark is
  `move-running`, no passkey signs in and none is added or removed. The sign-in is handed over only with a release that opens sessions
  with an emergency link and while the other app confirms the connection.
  The beginning ends every session, and while the move runs no passkey confirms one. Taking the sign-in back also ends the connection to
  the other app. `auditus-restore` refuses while the move runs; copy it to the server again. Five new kinds of the sign-in log (29 to
  33) record the steps, three of them are alerts. Migration `SignInMoveEvents`.
  `RELEASE` has the line `app-access 1`: while a token issued for another app or a connection paired by root is valid, the renewed
  `auditus-install-release` does not switch to a release without it. An unknown `--` switch ends the process with exit code 2.
  With `own_door_mark = at-house` the reset ends every access and keeps the owner row; with every other value it refuses.
  Ending a session and every change of the access data now delete a waiting link code; connected apps stay.
  `auditus-reset-owner --confirm` takes the shared lock of `auditus-install-release`, `auditus-restore` and `auditus-backup`; copy
  the four scripts to the server again (`docs/deployment.md`, "One server script at a time").
  Rollback target: `0abb7191`; the new column stays in the database and the earlier release does not read it.

## Deployed up to 2026-12-24 (0abb7191)

### 2026-12-24: Wiederherstellen auf dem Server: eine Sperre, eine Sicherung davor, sauberes Abbrechen

- Für dich: `auditus-restore` sichert zuerst den jetzigen Stand, läuft nie gleichzeitig mit der Sicherung oder der Installation und stellt auch nach
  einem Abbruch den vorherigen Stand wieder her. Solange eine Wiederherstellung offen ist, schreibt und löscht die Sicherung nichts.
  Am Ende nennt das Skript auch Passkeys und Authenticator-App zum Prüfen.
- Technical: scripts and docs; `auditus-backup` and `auditus-restore` are delivered by hand (docs/deployment.md).

### 2026-12-24: Ein Verbindungscode gilt nur, solange die Anmeldung zählt

- Für dich: Wird die Anmeldung während des Erstellens beendet, bekommst du keinen Code; erstelle nach der Anmeldung einen neuen.

### 2026-12-24: Klare Meldung, wenn sich die Anmeldedaten unterdessen geändert haben

- Für dich: Ändern sich deine Anmeldedaten, während du selbst etwas daran änderst, bleibst du angemeldet und liest, dass nichts
  gespeichert wurde und du es noch einmal versuchen sollst.

### 2026-12-24: Nach dem Abbrechen steht da, was als Nächstes zu tun ist

- Für dich: Die Seite zum Abbrechen hat danach einen Knopf zur Anmeldung, die ins Profil führt; die Meldung im Programm nennt
  Passwort und neue Wiederherstellungscodes.
- Dodi: nein, der Wissenstext zum Wiederherstellungsweg nennt beides schon.
- Technical: UI only. No migration.

### 2026-12-24: "Überall abmelden" sagt, was bestehen bleibt

- Für dich: Die Rückfrage nennt jetzt, dass Zugänge für KI-Werkzeuge, die Browser-Erweiterung, den Bot und verbundene Apps bleiben
  und wo du sie entfernst.
- Dodi: ja, der Wissenstext zur Anmeldung nennt das.
- Technical: texts only. No migration.

### 2026-12-24: Nach einer Rücksicherung beendet ein Befehl die zurückgebrachten Zugänge

- Für dich: Spielst du eine Sicherung zurück, erledigt `auditus-restore` alle Schritte. Danach sind alle Anmeldungen, Zugänge für
  KI-Werkzeuge, verbundene Apps und Browser-Erweiterungen beendet. Erzeuge nach der Anmeldung neue Wiederherstellungscodes. Ein
  Passkey, der beim Sichern noch in der Wartezeit war, wird entfernt. Die alte Datenbank und der alte Schlüsselbund bleiben
  liegen, bis du sie von Hand löschst; scheitert die Rücksicherung, läuft der Stand von vorher weiter.
- Dodi: nein, das ist eine Sache der Installation.
- Technical: command `--after-restore` (`--confirm` to run), script `deploy/auditus-restore`, line `after-restore` in `RELEASE`. No
  migration. On an existing server install the new unit `auditus-api.service` (then `systemctl daemon-reload`), the new
  `install-release.sh` and `auditus-restore` once (`docs/deployment.md`, "Delivering the restore command to a running server").

## Deployed up to 2026-12-24 (195c4729)

### 2026-12-24: Zugangsdaten ändern und Wiederherstellungsweg abbrechen

- Für dich: Passwort, Authenticator-App, Wiederherstellungscodes und Passkeys änderst du aus einer laufenden Sitzung. Ist sie inzwischen beendet, wird
  nichts gespeichert und du meldest dich neu an. Nach neuen Wiederherstellungscodes beginnt eine Anmeldung, die gerade läuft, von
  vorn; angemeldete Geräte bleiben angemeldet. Brichst du den Wiederherstellungsweg selbst ab, meldest du Anmeldungen, die
  gerade laufen, neu an.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: these writes check the acting session and the credential version under the owner row lock; a cancel the owner asks
  for always raises the version, and so do new recovery codes, which end no session. No migration.

## Deployed up to 2026-12-24 (1b3ab228)

### 2026-12-24: Vorlesen ausschalten mit Wiederherstellungscode, klarere Meldungen nach Ablehnung und Abbruch

- Für dich: Auch in einer Sitzung mit Wiederherstellungscode kannst du vorgelesene Antworten ausschalten; zum Einschalten brauchst du
  die normale Anmeldung. Lehnt Auditus eine solche Änderung ab, zeigen die Felder für Abruf-Plan und Überblick wieder den
  gespeicherten Wert, und der Zuschneide-Dialog des Profilbilds schliesst. Brichst du die Bestätigung der Anmeldung ab, heisst es
  «Abgebrochen, nichts geändert». Die Abmeldefrage nennt neben dem Passwort den Code der Authenticator-App, wenn eine eingerichtet
  ist. Kann ein Teil der Oberfläche nach einem Update nicht geladen werden, lädt Auditus die Seite neu oder bietet es an.
- Dodi: ja, die Wissenstexte zum Wiederherstellungsweg und zu den Aktionen nennen das Ausschalten.
- Technical: `PUT api/speech/voice/spoken-replies` needs an unrestricted session only to switch spoken replies on; the assistant
  follows the same rule on confirm and undo. The setup script of the supervised run asks for the password again when a change needs a
  fresh sign-in. No migration.

### 2026-12-24: Neue Anbieter-Adresse sagt, wohin Aufnahmen und Texte gehen

- Für dich: Änderst du bei einem Anbieter, der für die Spracherkennung oder die Korrektur gewählt ist, den Server der Adresse,
  sagt der Dialog in einem Satz, an welchen Host Aufnahmen bzw. Texte künftig gehen.
- Dodi: ja, der Wissenstext zur Namensliste und KI-Korrektur nennt das.
- Technical: UI only. `provider-edit-dialog` reads `GET api/speech/settings` when it opens. No migration.

### 2026-12-24: Zurücksetzen und "überall abmelden" laufen auch gleichzeitig durch

- Für dich: Setzt du Auditus auf dem Rechner zurück, während gerade "überall abmelden" läuft, werden beide fertig.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: both resets (`--reset-owner` and `reset-password.ps1`) lock the owner row first in their transaction, the same order as
  every change that ends sessions. No migration.

### 2026-12-24: Eine laufende Anmeldung gilt nur für den Stand der Zugangsdaten, mit dem sie begonnen hat

- Für dich: Meldest du dich überall ab, änderst du das Passwort, schaltest du die Authenticator-App ein oder aus oder entfernst du
  einen Passkey (auch einen noch wartenden, den ein Abbruch des Wiederherstellungswegs löscht), öffnet eine Anmeldung, die in diesem Moment läuft, keine Sitzung. Dann meldest du dich neu an.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: new column `owner_account.credential_version` (`bigint NOT NULL`, the database default draws a random start per row, also for the existing row), compared under the owner row lock when a
  session is added. Migration `OwnerCredentialVersion`.

### 2026-12-24: Die Startprüfung läuft vor der Datenbank

- Für dich: Lehnt die Prüfung der Bibliothek vor dem Start eine Einstellung ab, startet Auditus nicht und fasst die Datenbank nicht an.
  Der Grund steht wie bisher im Protokoll (`journalctl -u auditus-api`).
- Dodi: nein, für die Bedienung ändert sich nichts.
- Technical: `Program` runs the library's `KcHostingStartCheckService.StartingAsync` before the migration, the seeding and
  `OwnerStartup`; the host runs it again at its start and logs the warnings. The other start checks (bound listeners and socket file
  mode, the host's other start services, the owner check in `OwnerStartup`) run where they ran before. No migration.

### 2026-12-24: Vor dem Umschalten prüft die neue Version den Schlüsselbund

- Für dich: Beim Ausliefern fragt der Server die neue Version zuerst, ob sie den Schlüsselbund benutzen kann. Wenn nicht, bleibt die
  alte Version laufen. Findet sie gar keinen Schlüssel, obwohl schon eine Version installiert ist, bleibt ebenfalls die alte laufen.
  **Vor dem nächsten Ausliefern** `deploy/install-release.sh` auf den Server kopieren (zum Beispiel nach `/root/`) und dort einmal
  `install -m 0755 /root/install-release.sh /usr/local/sbin/auditus-install-release` ausführen.
- Dodi: nein, das ist eine Sache der Installation.
- Technical: command `--check-key-ring` (answers `yes`, `empty` or `no`; `empty` only passes a first installation), line `keyring-check` in `RELEASE`, `install-release.sh` asks before
  the switch. Workflow `auditus-linux-server.yml` runs the server checks on Linux. `deploy/tests/rollback-probe.sh` checks that the
  previous release starts again on the same settings, database and key ring; started by hand, the workflow runs it too. No migration.

### 2026-12-24: Auditus sagt der gemeinsamen Bibliothek, dass es auf einem Server läuft

- Für dich: An der Bedienung ändert sich auf dem Server nichts, deine Anmeldung bleibt gültig. Auditus prüft beim Start mehr:
  läuft es dort nicht an, nennt das Protokoll den Grund (`journalctl -u auditus-api`), meist eine Einstellung zum Schlüsselbund, zum
  Zertifikat oder zum Ordner des Sockets. Auf dem eigenen Computer und im lokalen Netz bleibt alles wie vorher.
- Dodi: nein, für die Bedienung ändert sich nichts.
- Technical: the internet mode runs the library's server mode (`Hosting.Mode = Server`): forwarded headers, proxy-socket marking,
  `/mcp` access (`Mcp.ServerAccess`), Permissions-Policy, CSP and Origin rule come from the library; Auditus' own forwarded-headers
  call and `ProxySocketConnection` are removed. The internet mode no longer starts in the `Development` environment. No migration.
  Details in `docs/klacks-divergences.md`, "Server mode".

### 2026-12-24: CogiArt.Common (pin a104c33)

- Für dich: Eine verbundene App auf demselben Computer (gleiches Benutzerkonto, über eine lokale Adresse verbunden) bekommt jetzt
  auch die lokalen Modell-Dienste, zum Beispiel ein lokales Ollama. Beide Apps brauchen dafür den neuen Stand.
- Für dich: Beim neuen Verbindungs-Code nennt der Haken für die gemeinsamen Einstellungen, was geteilt wird.
- Dodi: ja, der Wissenstext zu verbundenen Apps nennt die Ausnahme für denselben Computer.
- Technical: CogiArt.Common 6e76e46 to a104c33. No migration (no table of the areas Auditus uses changed). The sign-in-only side
  stays off. Details in `docs/klacks-divergences.md`, "Pin a104c33".

### 2026-12-24: Die Übersicht sagt deutlich, wenn der automatische Abruf aus ist

- Für dich: Ist der automatische Abruf aus, steht das als Hinweis auf der Kachel «Abruf», mit einem Link zur Einstellung. Hat
  ihn der Server abgeschaltet, steht das ohne Link da, weil der Schalter dann nichts bewirkt. Nach einem Neustart zeigt die Kachel
  den letzten Abrufversuch statt nur «Noch kein Abruf seit dem Start.»; ein Versuch kann auch fehlgeschlagen sein.
- Dodi: ja, der Wissenstext zum automatischen Abruf nennt das.
- Technical: `GET api/pipeline/status` adds `disabledByServer`. The last attempt is the newest `lastSyncUtc` of the accounts that
  are not linked devices. No migration.

## Deployed up to 2026-12-24 (ae96630a)

Everything below is on the server. Earlier deploys were not dated here one by one.

### 2026-12-24: Mit Wiederherstellungscode brauchen weitere Einstellungen die normale Anmeldung

- Für dich: In einer Sitzung mit Wiederherstellungscode lassen sich Abruf-Plan, Überblick, Spracheinstellungen, vorgelesene
  Antworten und Profilbild nicht ändern, auch nicht über den Assistenten. Dafür meldest du dich mit deinem Passkey oder mit Passwort
  und App-Code an.
- Dodi: ja, die Wissenstexte zum Wiederherstellungsweg und zu den Aktionen nennen das.
- Technical: `PUT api/settings/polling`, `PUT api/settings/briefing`, `PUT api/speech/settings`, `PUT api/speech/voice/spoken-replies`
  and `PUT api/profile/picture` need an unrestricted session; the assistant refuses the matching actions on confirm and undo.
  No migration.

### 2026-12-24: Löschen von Konto und KI-Anbieter und die Wahl des Standardmodells verlangen eine frische Anmeldung

- Für dich: Konto löschen, KI-Anbieter löschen und das Standardmodell wählen verlangen, dass du die Anmeldung bestätigst, wenn die
  letzte über 15 Minuten her ist.
- Dodi: ja, die Wissenstexte zu Konten und KI-Anbietern nennen das.
- Technical: `DELETE api/source-accounts/{id}`, `DELETE api/llm/providers/{providerId}` and `PUT api/llm/models/{modelId}/default`
  need an unrestricted session with a fresh sign-in. No migration.

### 2026-12-24: Die Datenbank auf dem Server ist nur noch für Auditus offen

- Für dich: Auf dem Server darf sich nur noch Auditus (und der Datenbank-Verwalter) mit der Datenbank von Auditus verbinden. Gilt ab
  dem nächsten Lauf von `server-setup.sh`.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: `server-setup.sh` runs `REVOKE CONNECT ON DATABASE auditus FROM PUBLIC` on every run. No migration.

### 2026-12-24: CogiArt.Common R2 (pin 6e76e46)

- Für dich: Bei der Spracherkennung ändert sich für deine gespeicherte Wahl nichts. Eine schon gewählte Cloud-Erkennung bleibt an,
  Auditus fragt dafür **nicht** neu nach Anbieter und Host: die neue Zustimmung der Bibliothek gilt nur für Apps, die selbst mit
  einer anderen App verbunden sind, und das ist Auditus heute nicht. Ohne eigene Wahl gilt weiter die lokale Erkennung; einen Cloud-Dienst
  nimmt Auditus nie von selbst.
- Verbundene Apps (Dictor, Ratio): Sie fragen nach ihrem eigenen Update auf diesen Bibliotheksstand einmal, bevor Aufnahmen oder
  Texte zur Korrektur an einen Cloud-Dienst gehen. Bis dahin bleibt das dort aus.
- Neu: Die Pause, nach der eine Aufnahme endet, wird auf dem Server gespeichert und gilt für alle deine Geräte. Eine früher
  eingestellte Pause steht nur im Browser, bis du den Regler einmal bewegst.
- Neu: Bei einer verbundenen App kannst du zusätzlich zu den KI-Anbietern die Spracheinstellungen und deine Namensliste teilen
  (beim neuen Code ist der Haken schon gesetzt: nimm ihn weg, wenn nur die KI-Anbieter geteilt werden sollen;
  eine bestehende Verbindung bekommt ihn erst, wenn du ihn dort setzt, frisch angemeldet). Die Namensliste kann
  Personennamen enthalten. Ohne Haken wird nur geteilt, was bisher geteilt wurde.
- Neu, nur mit einem gemeinsamen Haus: Zahnrad und Profil führen dann ins Haus, und
  Auditus meldet ihm seine Abschnitte. KI und Sprache stehen dann unter «Auditus», weil Auditus seine eigenen behält; Darstellung
  und Sprache der Oberfläche stehen dann nur im Haus. Ohne Haus sieht alles aus wie vorher.
- Live prüfen (nur du kannst es): Einstellungen und Profil im Browser und in Ianus ansehen (auch die Symbole, ihre Regeln kommen
  jetzt aus dem gemeinsamen Stil), eine Aufnahme mit deiner gewählten Erkennung machen.
- Dodi: ja, die Wissenstexte zu verbundenen Apps und zum Mikrofon nennen das Neue.
- Technical: CogiArt.Common pin `0674c97` -> `6e76e46`. One migration `SpeechPause` (`speech_setting.speech_pause_ms`, nullable
  int); the previous release starts and reads and writes the speech settings on the new schema. New routes
  `POST`/`DELETE api/speech/settings/cloud-consent` (409/404 in Auditus) and `PUT api/speech/voice/spoken-replies`.

### 2026-12-24: Zurücksetzen trennt auch eine gleichzeitig verbundene App

- Für dich: Wird genau beim Zurücksetzen des Passworts ein Verbindungscode eingelöst, ist diese App danach trotzdem getrennt. Bisher
  konnte sie verbunden bleiben.
- Dodi: nein, für dich ändert sich an der Bedienung nichts.
- Technical: `OwnerReset` and `reset-password.ps1` delete the waiting codes by a statement of their own before revoking, in the same
  transaction. No migration, CogiArt.Common unchanged.

### 2026-12-23: MCP für Programme auf demselben Server

- Für dich: Auf einem Linux-Server kann ein Programm auf demselben Server (zum Beispiel Ratio) Auditus lesen. Standardmässig aus. Von
  aussen bleibt `/mcp` geschlossen, auch mit Token.
- Einschalten (nur du): **nur** das Caddyfile ersetzen (sichern, vergleichen, Hostname eintragen, `caddy validate`, neu laden; nicht
  `server-setup.sh` erneut ausführen), in `/etc/auditus/auditus.env` `Auditus__Mcp__AllowFromSameMachine=true`, Dienst neu starten, dann
  in den Einstellungen den Schalter setzen und einen Token erstellen (`docs/deployment.md`, «MCP for programs on the same server»).
- Tokens vom PC gelten auf dem Server nicht (dort beginnen sie mit `auditus_server_mcp_`). Nach einem Umzug des Datenordners stehen die
  alten noch als aktiv in der Liste; widerrufe sie dort.
- Live prüfen (nur du kannst es): vom Server aus geht `/mcp` mit Token, von deinem PC aus antwortet er 404.
- Dodi: ja, die Wissenstexte nennen den neuen Zustand.
- Technical: setting `Auditus:Mcp:AllowFromSameMachine`; `GET /api/mcp-access` has the new field `sameMachineOnly`; new lock in
  `deploy/Caddyfile`. No migration, request guard unchanged, CogiArt.Common unchanged.

### 2026-12-23: gemeinsamer App-Rahmen (pin 0674c97)

- Für dich: Kopfzeile, Seitenleiste, Fusszeile und die Suche sind jetzt der Rahmen, den alle CogiArt-Apps teilen. Einstellungen zeigen oben
  «Allgemein» (in Ianus «Für alle Apps») mit KI und Sprache, darunter «Auditus» mit Konten, Abruf (automatisches Lesen und
  Startbriefing), Benachrichtigungen, externe KI-Werkzeuge und Kanal-Tresor. «Mein Profil» heisst «Profil»:
  oben Darstellung und Bild, darunter unter «Auditus» Passwort, zweiter Faktor, Passkeys, Geräte, offene Änderungen und Anmeldungen.
- Verhalten geändert: Solange ein Verbindungscode, ein Kopplungscode, ein MCP-Token oder unbestätigte Wiederherstellungscodes angezeigt
  werden oder eine Eingabe noch nicht gespeichert ist, fragt Auditus vor dem Verlassen der Seite, beim Neuladen und beim Schliessen nach.
- Sichtbar anders: Die nicht gewählten Symbole der Seitenleiste sind gedämpfter, die Glocke hat keinen gelben Hintergrund mehr (die Zahl
  bleibt).
- Live prüfen (nur du kannst es): im Client das Textfenster in Ianus ansehen.
- Dodi: ja, die Texte nennen jetzt «Profil».
- Technical: CogiArt.Common pin `844ced4` -> `0674c97`; own header, nav, footer and search components removed. No settings or
  database change of Auditus; the library's app-link code changed (a disconnecting app signs off at its source).

### 2026-12-23: a held key confirms nothing, shared font (pin 844ced4)

- Für dich: Auf den Aktionskarten des Assistenten und in diesen Dialogen bestätigt eine gedrückt gehaltene Enter- oder Leertaste nichts mehr:
  Löschen-Rückfrage, erneute Anmeldung, «Solche nicht mehr in Auditus», Verarbeitungsmodus, Plugin installieren (die übrigen Dialoge noch
  nicht). Die Enter, die einen Dialog bestätigt hat, öffnet ihn
  nicht gleich wieder. Die Fehlermeldung beim Übergeben von Text ist in der Leiste kurz; der ganze Satz steht im Tooltip und für die
  Sprachausgabe des Bildschirmlesers.
- Live prüfen (nur du kannst es): eine Löschen-Rückfrage mit gehaltener Enter bestätigen; Schrift in Browser, Leiste und Panel ansehen
  (die dünne Stärke 300 gibt es nicht mehr).
- Dodi: nein, keine neue Regel, die er erklären muss.
- Technical: CogiArt.Common pin `4f1569e`/`1a79f77` -> `844ced4`. Roboto comes from the library (`kc-fonts.scss` in `angular.json`),
  `@fontsource/roboto` is removed, licence catalogue updated. `openGuardedDialog` refuses a repeated
  Enter on the trigger (`refuseHeldEnter`). Four `--kcRoleFill*` tokens added to `color-themes.scss`. No API contract, settings or database change by Auditus.

### 2026-12-23: the bar in Ianus recognises the app a text is meant for (pin 4f1569e)

- Für dich: Läuft Auditus in Ianus neben den anderen Apps, wechselt beim Tippen und Diktieren nur das Rollen-Symbol; mit Enter geht der Text an
  diese App und sie kommt nach vorne. Ein Klick auf das Symbol wechselt sofort, auch bei leerem Feld. Dein Text verschwindet erst, wenn die
  andere App ihn angenommen hat. Auditus nimmt selbst auch Text an; er bestätigt nie eine Aktionskarte und wird nur gesendet, wenn er
  nachweislich an diesem Computer getippt oder gesprochen wurde.
- **Verhalten geändert, auch im Browser:** Ein «ja» bestätigt eine Aktionskarte nur noch, wenn du es selbst getippt oder gesprochen hast.
  Ein eingefügtes, hineingezogenes oder durch Rückgängig wiederhergestelltes «ja» bestätigt nicht mehr (bisher tat es das). Sendest du es trotzdem, verfällt die Karte wie bei jeder anderen Nachricht; nimm vorher
  den Haken auf der Karte oder bitte den Assistenten erneut. Sonst ändert sich im Browser nichts.
- Live prüfen (nur du kannst es, braucht Ianus): in beide Richtungen übergeben, per Klick wechseln, bei offener Karte übergeben (Ablehnung).
- Dodi: ja, `AssistantBarInIanus` angepasst; erst mit dem nächsten Release sichtbar.
- Technical: CogiArt.Common pin `4f18a42` -> `4f1569e`. Shell contract 2 hand-over and role switch in `/bar` only. Both bars send the card id
  only when the field holds no foreign run. No API contract, settings or database change.

### 2026-12-23: connected apps can use Auditus' AI providers

- Für dich: In den Einstellungen, Bereich «KI», gibt es die Karte «Verbundene Apps». Mit einem Code holt sich eine andere
  CogiArt-App deine KI-Anbieter samt Schlüsseln; du trägst sie nur noch in Auditus ein.
- Live prüfen (nur du kannst es): Code erzeugen, in der zweiten App einfügen (deren Seite ist noch nicht in Auditus enthalten),
  Telegram-Alarm abwarten, App wieder trennen. Ein Server braucht dafür die neue Datenbank-Migration (läuft beim Start).
- Ein Zurücksetzen der Anmeldung auf dem Server trennt alle verbundenen Apps. «Überall abmelden» und ein Passwortwechsel löschen
  nur einen wartenden Code. Ohne Empfänger für Sicherheitsmeldungen sagt die Karte das nach «App verbinden».
- Ebenfalls behoben: Als Adresse eines KI-Anbieters gelten nur noch http und https.
- Dodi: neues Thema «connected_apps», Security-Alerts, Anmeldung und Wiederherstellungsweg ergänzt.
- Technical: library area AppLink with `SourceEnabled` only; routes `api/app-link/*`; migration `AppLinkClients` (table
  `app_link_client`, sign-in event kind 26); one new request-guard exception (POST `api/app-link/exchange`, exact path).

### 2026-12-22: theme, language and reading aloud across windows (pin 1a79f77)

- Für dich: Stellst du Thema oder Sprache in einem Fenster um, ziehen die anderen offenen Fenster von selbst nach. Vorgelesen wird in
  einem versteckten Fenster nur noch innerhalb von Ianus nicht; im Browser und am Telefon läuft es weiter.
- Live prüfen (nur du kannst es): zwei Fenster offen, Thema umstellen; in Ianus die Leiste während des Vorlesens einklappen.
- Dodi: nein, keine neue Regel, die er erklären muss.
- Technical: CogiArt.Common pin `4f18a42` -> `1a79f77`. No API, database or security change.

### 2026-12-22: the round bar, fold keeps everything (pin 4f18a42)

- Für dich: Die Eingabeleiste ist jetzt halbrund mit dünnem Rand in der Rollenfarbe, im Browser, am Telefon und in Ianus. Eingeklappt
  zeigt sie im Browser einen Kreis mit dem Ohr statt des Roboters. Mit dem aktuellen Ianus bleibt beim Einklappen alles stehen; die
  Sperre gegen das Einklappen greift nur noch mit einem älteren Ianus.
  Hinweise zum Mikrofon stehen jetzt als eigene Karte über der Leiste, damit das Feld auch auf dem Telefon breit bleibt.
- Live prüfen (nur du kannst es): Leiste am Telefon ansehen; in Ianus mit Text im Feld einklappen und wieder öffnen.
- Dodi: ja, `AssistantBar`, `AssistantBarInIanus` und `WhatTheAssistantCanDo` angepasst; erst mit dem nächsten Release sichtbar.
- Technical: CogiArt.Common pin `774c34a` -> `4f18a42`. Field edge and fill come from the library. New bar tokens in
  `standard-tokens.scss`. `SHELL_RELOADS_ON_FOLD` is derived from the marker (`keepsOnFold`). No API contract or database change by Auditus.

### 2026-12-22: Auditus as a role in Ianus, the web side (pin 774c34a)

- Für dich: Läuft Auditus in Ianus, haben die Seiten keine eigene Eingabeleiste mehr. Ianus zeigt die Leiste als eigenes Fenster
  (`/bar`), das Gespräch mit den Karten als zweites (`/panel`). Im normalen Browser bleibt alles wie bisher. Noch nicht in Ianus:
  Begrüssung, Erklär-Symbole, Vorlese-Symbol pro Antwort, und der passende Kanal-Dialog öffnet sich nicht von selbst. Wird das Leisten-Fenster verdeckt, während eine
  vorgelesene Antwort das Mikrofon zum Unterbrechen offen hält, stoppt die Stimme.
- Live prüfen (nur du kannst es, braucht Ianus mit der Rolle): anmelden, fragen, Karte im Panel bestätigen und zurücknehmen,
  diktieren und dabei die Rolle wechseln, Escape, Abmelden im Textfenster.
- Nach der Prüfung: Die Leiste klappt nicht ein, solange Diktat oder Antwort laufen, eine Karte offen ist oder ungesendeter Text im Feld
  steht (Ianus lädt beim Einklappen neu); sie sagt warum. Thema, Sprache und Sprech-Vorgaben aus dem Textfenster kommen in Leiste und
  Panel an. «Assistent hilft», Vorlesen von Briefing und Warnbanner und der Stimmen-Fehler im Panel gehen jetzt. Jedes Verstecken der
  Leiste stoppt das Vorlesen. Das Panel hat nur noch eine Bildlaufleiste, das Eingabefeld keinen dunklen Kasten beim Fokus, die
  Bildlaufleisten folgen dem hellen oder dunklen Thema.
- Dodi: ja, neuer Text `AssistantBarInIanus`, `AssistantBar` ergänzt; das Wissen steckt im API-Bauteil, also erst mit dem
  nächsten Release sichtbar.
- Technical: CogiArt.Common pin `ee00ce0` -> `774c34a`; routes `/bar` and `/panel` outside the shell; the bar window owns the
  assistant turn, other windows inside the shell get `AssistantTurnMirrorService` over the same-origin BroadcastChannel
  `auditus-assistant`. Signal paths are copies of the shell's contract 1. No API contract, database or storage change.

### 2026-12-21: the bar takes over what the library offered (no pin change)

- Für dich: In der Eingabeleiste «Ianus» ist das Mikrofon-Symbol gesperrt, solange eine Antwort läuft (Screenreader: deaktiviert); ein
  Klick schaltet dann den Sprechmodus nicht mehr um. Eine Aufnahme, die das Mithören während der Antwort gestartet hat, beendest du weiter
  mit einem Klick. Pos1 auf dem Griff setzt die Leiste sofort zurück, auch gleich nach dem Ziehen (nur ein Doppelklick direkt nach zwei
  schnellen Zügen zählt weiter nicht als Zurücksetzen). Ein eingefügter oder hineingezogener Text schliesst die Begrüssung und löscht den
  Mikrofon-Hinweis wie getippter Text. Der Gesprächs-Knopf zeigt für Screenreader auf das Gespräch (`aria-controls`).
- Live prüfen (nur du kannst es): Frage stellen, während die Antwort läuft das Mikrofon anklicken (gesperrt, kein Umschalten); nach dem
  Ziehen sofort Pos1 auf dem Griff; Text einfügen, Begrüssung verschwindet.
- Dodi: ja, `AssistantBar` nennt das gesperrte Mikrofon während einer Antwort und den Verweis des Gesprächs-Knopfs; das Wissen steckt im
  API-Bauteil, also erst mit dem nächsten Release sichtbar.
- Technical: no pin change. `assistant-bar.component`: `[microphoneLocked]` (answer runs and not recording), `moveHomeRequested` and
  `moveResetRequested` instead of `moveReset` (guard only on the double click), `textChange` instead of the own `input` listener,
  `microphonePressed` instead of the click listener with a DOM lookup, `KcBarTranscriptDirective` on the transcript. `moveStarted` start
  position not taken (reason in `docs/klacks-divergences.md`). The specs "known gap" for the busy microphone (two), the paste and `moveStarted`
  are replaced by behaviour specs; only the pointer-capture gap stays. No API contract, database or storage change.

### 2026-12-21: library pin bb298af, the «Gespeichert» hint is back

- Für dich: Beim Speichern der Spracheinstellungen (Erkennung, Stimme, Namensliste) erscheint der Hinweis «Gespeichert.» wieder; er
  war seit der Umstellung auf die Bibliothek (D0) weg. Dasselbe gilt für das Erstellen und Widerrufen eines Zugriffs-Tokens (Zugang für
  externe KI-Werkzeuge): «Token erstellt.» und «Token widerrufen.». Die Eingabeleiste «Ianus» zeigt jetzt: das Mikrofon dreht sich beim
  Starten und beim Erkennen, beim Mithören für das Unterbrechen steht «Hört auf eine Unterbrechung»; der Griff nennt im Hinweis die
  Pfeiltasten und Pos1; Pfeiltasten mit Strg, Alt oder Meta verschieben die Leiste nicht mehr (sie bleiben dem Browser); Einklappen und
  Gespräch melden ihren Zustand an Screenreader (aufgeklappt/zugeklappt). Der Name der Zeile für Screenreader lautet jetzt «Ianus, Rolle
  Auditus» (vorher «Auditus: Ianus»).
- Live prüfen: Spracheinstellung ändern, Hinweis «Gespeichert.» erscheint grün und verschwindet nach wenigen Sekunden; Token erstellen und
  widerrufen; Mikrofon anklicken: Spinner beim Starten; Screenreader liest «Ianus, Rolle Auditus».
- Dodi: ja, der Wissenstext `AssistantBar` ist angepasst (Name «Ianus, role Auditus», Pfeiltasten mit Strg/Alt/Meta, Spinner und
  «Listening for an interruption»); das Wissen steckt im API-Bauteil, also erst mit dem nächsten Release sichtbar. Die Rückkehr der
  Hinweise «Gespeichert» braucht kein Wissen.
- Technical: CogiArt.Common pin b07fec9 to bb298af (details and the list of closed library gaps in `docs/klacks-divergences.md`). `ToastKcNotifier`
  implements `KcNotifier.success` (success toast of the translated key). `assistant-bar.component.spec.ts`: the conversation toggle asserts
  `aria-expanded` (no `aria-pressed`), the specs for the listening state, the spinner, the grip keys, the modifier arrow key and the
  fold/conversation aria now state the new behaviour; the RTL fold spec is removed (CSS only). No API contract, database or storage change.

### 2026-12-20: role icon of the bar in a fixed colour (library pin b07fec9)

- Für dich: Das Ohr-Symbol am Anfang der Eingabeleiste «Ianus» ist jetzt die Symbol-Komponente der Bibliothek und hat immer die feste Farbe seiner Rolle (Türkis, wie der Streifen der Leiste); es sieht sonst gleich aus. Live prüfen (nur du kannst es): Farbe und Grösse des Ohrs in hellem und dunklem Modus.
- Dodi: nein, keine Änderung am Wissen (die Leiste wird dort ohne Farbangabe erklärt).
- Technical: CogiArt.Common pin b2e34f4 to b07fec9 (details in docs/klacks-divergences.md); no app code, API, database or storage change. Only the spec helper BAR_FRAME.earIcon is now the element kc-icon-ear and the frame spec checks its role class.

### 2026-12-20: the unified bar «Ianus», phone, docs and Dodi knowledge (D6)

- Für dich: Die Eingabeleiste von Dodi ist jetzt durchgehend die gemeinsame Leiste «Ianus» der Klacks-Apps; ihre Rolle in Auditus heisst
  «Auditus», die Zeile heisst «Auditus: Ianus» (Dodi steht nicht in der Leiste). Die Einträge dazu stehen unten in dieser Reihenfolge, neuester
  zuerst: D5 (Leertaste und Symbole), D4 (Einklappen, Gespräch, Blasen), D3 (Verschieben), D2 (Leiste im Rahmen), D0 (Sprache auf der
  Bibliothek); D1 war nur ein Basislauf und hat keinen Eintrag. Neu in D6: Dodi kann die Leiste erklären (Name und Rolle, Verschieben mit
  Ziehen, Pfeiltasten (10 Pixel) und Pos1, Einklappen, Gespräch ein-/ausblenden, die Markierung «Nicht korrigiert», Leertaste halten zum
  Sprechen); auf dem Handy nimmt das Mikrofon-Symbol selbst auf und die Leiste bietet keinen Sprechmodus-Schalter (jetzt getestet);
  README, Ui-README und die Liste der Bibliothekslücken sind nachgezogen. Bekannte Abweichung, die du kennen solltest: Shift+Enter sendet
  nicht, macht im einzeiligen Feld aber auch keine neue Zeile (gewollt war «neue Zeile»; das Feld bleibt einzeilig).
- Live prüfen (nur du kannst es): Pfeiltasten und Pos1 auf dem Griff; Einklappen und Ausklappen; Leertaste halten mit echtem Mikrofon; Handy-Layout
  und Aufnahme per Symbol; Leiste über dem Erklär-Dialog; Screenreader. Dodi fragen: «Wie heisst die Leiste?», «Wie verschiebe ich sie?»,
  «Was heisst Nicht korrigiert?».
- Dodi: ja, neuer Wissenstext `AssistantBar` (Thema `assistant_bar`); `WhatTheAssistantCanDo` verweist nur noch darauf (dort gekürzt),
  `MicrophoneInput` verweist auf ihn. Das Wissen steckt im API-Bauteil: erst mit dem nächsten Release sichtbar.
- Technical: no database, storage-key or API contract change. New `AuditusKnowledgeTopic.AssistantBar` with embedded `AssistantBar.md` (2.7k
  chars; the catalogue tests need no other registration). New spec "on a phone the icon records itself ..." and known-gap pins for the fold
  icon in a right-to-left page and the grip hint without keys; `no-local-hold-to-talk.guard.spec.ts` also matches double-quoted key
  comparisons; the bar spec takes `KC_BAR_GRIP_STEP` from `@cogiart/common/bar`. The list of library gaps is one section of
  `docs/klacks-divergences.md`.

### 2026-12-20: hold-to-talk restore and icon set of the assistant bar (D5)

- Für dich: Keine sichtbare Änderung. Hältst du die Leertaste in einem Feld mit Text, nimmt die Leiste das getippte Leerzeichen weiter
  zurück, auch wenn sich das Feld in der Haltezeit geändert hat (wie vor der gemeinsamen Leiste; die Bibliothek tut das nur mit der
  Einstellung `always`, die jetzt gesetzt ist). Ein neuer Wächter verhindert, dass die lokale Leertasten-Logik zurückkehrt.
- Live prüfen: Text tippen, Leertaste halten und sprechen, Text bleibt ohne zusätzliches Leerzeichen.
- Dodi: `MicrophoneInput` sagt nur noch, dass ein Halten der Leertaste das getippte Leerzeichen zurücknimmt (ohne Bedingung).
- Technical: `ASSISTANT_BAR_ICONS` holds only robot, stopSpeaking and original; the field has `kcBarRestore="always"`; new guard
  `no-local-hold-to-talk.guard.spec.ts`.

### 2026-12-20: fold, conversation toggle and bubbles through the frame slots (D4)

- Für dich: Das Einklappen und das Ein-/Ausblenden des Gesprächs sind jetzt die Symbole des gemeinsamen Rahmens. Sichtbar anders: Der
  Tooltip des Einklapp-Symbols lautet «Leiste einklappen» (früher «Eingabe einklappen»); das Einklapp-Symbol wird in Sprachen von
  rechts nach links nicht mehr gespiegelt; Screenreader hören bei beiden Symbolen kein «ausgeklappt/gesteuert» mehr (das
  Gespräch-Symbol meldet «gedrückt»). Das Einklappen ist weiter gesperrt, solange eine Aufnahme oder eine Antwort läuft; Begrüssung und
  Kanal-Hilfe stehen weiter über (oder, nahe am oberen Rand, unter) der Zeile, das Gespräch als Überlagerung. Esc und Tippen schliessen die
  Begrüssung wie vorher (auch ein eingefügter Text).
- Live prüfen: Einklappen bei Aufnahme gesperrt; Einklappen, Rundsymbol, Ausklappen; Gespräch ein/aus; Begrüssung über und unter der Zeile;
  Esc im Feld und ausserhalb der Leiste; Screenreader.
- Dodi: ja, Wissenstext `AssistantBar` (Einklappen, Gespräch ein-/ausblenden, Esc).
- Technical: the own fold button and conversation toggle of `AssistantBarComponent` are deleted (`canFold`, `foldRequested`,
  `conversationShown`, `conversationToggled`); the keys `assistant.bar.collapse` and `assistant.overlay.open` are deleted.

### 2026-12-20: placement of the assistant bar on the shared frame (D3)

- Für dich: Der Griff am Anfang der Leiste ist jetzt der des gemeinsamen Rahmens. Verschieben mit Maus, Finger oder Stift, Doppelklick
  oder Pos1 setzen die Leiste an den Standardplatz zurück, der Platz wird weiter pro Gerät gemerkt und die Leiste bleibt im Inhaltsbereich.
  Sichtbar anders: Die Pfeiltasten verschieben in Schritten von 10 statt 16 Pixeln; Tooltip und Hinweis des Griffs lauten wie in den
  anderen Apps («Leiste verschieben», «Ziehe, um die Leiste zu verschieben») und nennen die Pfeiltasten nicht mehr; Strg+Pfeil verschiebt
  jetzt auch; ein Zeiger, der sich nicht festhalten lässt, zieht trotzdem. Pos1 direkt nach einem Ziehen (unter einer halben Sekunde)
  zählt als Doppelklick-Schutz und tut nichts.
- Live prüfen: Leiste mit Maus, Finger und Stift ziehen; Pfeiltasten und Pos1 auf dem Griff; Doppelklick; Platz bleibt nach Neuladen;
  Leiste über einem offenen Dialog (Erklär-Symbol).
- Dodi: ja, Wissenstext `AssistantBar` (Leiste verschieben: ziehen, Pfeiltasten 10 Pixel, Pos1; Platz pro Gerät) und ein Verweis im Wissenstext `WhatTheAssistantCanDo`.
- Technical: the grip, its hint and the pointer handlers of `AssistantBarComponent` are the frame's (`moveStarted`, `pointerMoved`,
  `pointerEnded`, `movedBy`, `moveReset`; `rowElement` places the row); `moveOfKey`, `AssistantBarMoveKeys`, `KEY_STEP_PX`, `PRIMARY_BUTTON`
  and `RESET_KEY` and the keys `assistant.bar.move` and `assistant.bar.move-hint` are deleted. The role name of the bar is
  `assistant.bar.role-name` ("Auditus"); the D2 override of `bar.label` is gone, so the row reads "Auditus: Ianus".

### 2026-12-20: assistant bar on the shared bar frame (D2)

- Für dich: Die Eingabeleiste von Dodi sitzt jetzt im gemeinsamen Leistenrahmen, wie in Dictor. Was du siehst: links ein türkiser
  Streifen mit einem Ohr-Symbol (Dodi hört zu); der Name der Leiste für Screenreader und Tooltip lautet «Auditus: Ianus» (Rolle Auditus, Leiste Ianus; Dodi steht nicht in der Leiste). Hat die
  KI-Korrektur einen erkannten Text nicht erreicht, steht neben dem Mikrofon die Markierung «Nicht korrigiert», bis du den Text
  sendest. Die Beschriftungen des Mikrofons sind jetzt die der Bibliothek: «Sprechen», «Sprechmodus ein», «Sprechmodus aus»,
  «Aufnahme beenden» (Mikrofonpegel: «Mikrofonpegel»); Senden heisst «Senden», Stopp «Stopp». Der Hinweis des Mikrofons (zum Beispiel
  «Es wurde nichts erkannt …») steht in der Zeile selbst, nicht darüber. Esc wirkt nur, wenn der Fokus in der Leiste ist: es bricht
  eine Aufnahme ab, sonst schliesst es Gespräch und Begrüssung; Esc von anderer Stelle der Seite tut nichts. Shift+Enter sendet nicht und lässt die Taste dem Feld; weil Auditus' Feld einzeilig ist, entsteht dabei aber keine neue Zeile. Das
  weicht von der gedachten «neue Zeile» ab (bekannte Abweichung; das Feld wurde bewusst nicht zu einem mehrzeiligen gemacht). Strg-, Alt- oder
  Meta-Enter senden ebenfalls nicht, nur Enter ohne Zusatztaste sendet. Das war mit Angulars `keydown.enter` schon vorher so (Wirkung aus dem
  Tastenvergleich von Angular abgeleitet, nicht am alten Stand ausgeführt), neu ist nur, dass es getestet ist. Bekannte Lücken der
  gemeinsamen Leiste (zum Beispiel: beim Mithören für das Unterbrechen zeigt das Mikrofon keine eigene Anzeige, beim Öffnen des Mikrofons
  gibt es keinen Spinner, das Mikrofon bleibt während einer Antwort klickbar) stehen einmal in `docs/klacks-divergences.md`, Abschnitt
  «Library gaps of the shared bar (D2 to D5)».
- Live prüfen: Leiste sehen (Streifen, Ohr, Tooltip «Auditus: Ianus»); Sprechmodus ein-/ausschalten (Beschriftung wechselt); Leertaste
  halten, sprechen, loslassen; Aufnahme mit Esc abbrechen; Text mit Zeitüberschreitung der KI-Korrektur: Markierung «Nicht korrigiert»
  erscheint und verschwindet nach dem Senden; Shift+Enter sendet nicht (und macht im einzeiligen Feld keine neue Zeile); Unterbrechen nur live prüfbar; Handy: Symbol nimmt selbst auf.
- Dodi: ja, Wissenstexte `MicrophoneInput` (neue Beschriftungen und Markierung, Esc, Hinweis in der Zeile) und `AssistantBar` (Name Ianus, Rolle Auditus, Markierung «Nicht korrigiert»; die Lücken sind kein Thema für Nutzer).
- Technical: `AssistantBarComponent` renders `kc-bar` (role listen, own grip, fold, hint, field actions and transcript projected;
  `showGrip`, `showFold`, `showConversation` and `ownSpeechMessage` off); the own send/stop/microphone/meter markup and styles and the
  keys `assistant.send`, `assistant.stop` and `assistant.microphone.{level,listening,sending,start,starting,stop,talk-mode-*}` are
  deleted; the app catalogues leave `bar.label` ("Ianus") to the library and word only the role name `assistant.bar.role-name` ("Auditus"); `.kc-bar-microphone` is one constant
  (`ASSISTANT_BAR_MICROPHONE_SELECTOR`); `--kcRoleStripeListen` in `standard-tokens.scss`; `.shell-main` bottom padding recomputed (16 + 38 + 32 = 86px, `docs/style-tokens.md`).
  Library gaps: `docs/klacks-divergences.md`, section "Library gaps of the shared bar (D2 to D5)". No API, database or storage-key change.

### 2026-12-20: speech on the controllers of CogiArt.Common (D0)

- Für dich: Mikrofon, Leertaste, Vorlesen und die vier Karten im Bereich «Sprache» (Spracherkennung, Sprachausgabe, Namensliste,
  Mikrofon & Spracherkennung Test) laufen jetzt auf der gemeinsamen Bibliothek, wie in Dictor. Bedienung und gespeicherte
  Einstellungen (Mikrofon, Sprechpause, Unterbrechen, Sprechmodus) bleiben. Was sich ändert: Eine Aufnahme stoppt immer zuerst die
  vorgelesene Antwort. Antwortet der lokale Sprachdienst nicht, sagt die Leiste das mit dem Knopf «Modell wählen» (öffnet die
  Spracheinstellungen); es schaltet nie von selbst um. Kann die Stimme nicht sprechen, bleibt die Antwort Text und ein stiller Hinweis
  nennt den Grund, einmal pro Sitzung. Einmalig: Die aufgeklappten Erklärungen der Sprachkarten (Ids mit neuem Präfix `kc-`) sind danach
  alle wieder zugeklappt; alle anderen Erklärungen behalten ihren Zustand. Die Karten behalten Lautsprecher und Erklär-Symbol.
- Live prüfen: Echtes Mikrofon (Chrome oder Edge): Symbol anklicken, sprechen, Text erscheint; Leertaste halten in leerem Feld und
  in einem Feld mit Text (das Leerzeichen wird zurückgenommen); Aufnahme während einer vorgelesenen Antwort
  (Stimme stoppt zuerst); Unterbrechen beim Sprechen (Barge-in) nur live prüfbar; Handy: Symbol nimmt selbst auf; Mikrofontest-Karte
  (Prüfung, Aufnahme, Wiedergabe) und Namensliste; ohne laufenden Sprachdienst der Hinweis mit «Modell wählen».
- Dodi: ja, Wissenstext `MicrophoneInput` (Aufnahme stoppt die Stimme zuerst, Hinweis «Modell wählen»).
- Technical: `AssistantMicrophoneService`, the local audio capture, playback queue, speech preferences, the four card pages and
  their data services (139 files with specs and templates) are deleted; the bar provides the library's `SpeechInputController`
  (`kcHoldToTalk` until D2, since then the field directive `kcBarField`; `kc-speech-local-unreachable-hint`), `AssistantSpeechService` is a thin facade over `SpeechOutputController`, the cards
  are the library's `kc-speech-*-card` components, `KC_SPEECH_SETTINGS_OPENER` navigates to `/settings#speech`, the seven pseudonym
  token prefixes are `spokenTokenPrefixes`. New `ExplanationExtrasComponent` (config `explanationExtras`) gives the library's
  explanations Auditus' speaker and explain icon. No API, database or storage-key change.
  The initial budget warning in `angular.json` is raised from 1.00 MB to 1.05 MB (shared speech code of D0 plus app growth, about 18 kB, no
  defect); the 1.5 MB error limit stays.

### 2026-12-19: external AI tools (MCP) on CogiArt.Common

- Für dich: Die Karte «Externe KI-Werkzeuge (MCP)» sieht jetzt aus und funktioniert wie in Dictor. Statt «Schlüssel» heisst es
  «Token»; du erstellst ihn direkt in der Karte (Name, Bereich «Platzhalter» oder «Echte Daten»), ohne eigenen Dialog. «Echte Daten»
  verlangt weiterhin ein angekreuztes Kästchen, die Liste zeigt Warnsymbol und Aufrufe der letzten 30 Tage wie bisher. Deine
  bestehenden Schlüssel funktionieren als Token weiter, angeschlossene Werkzeuge musst du nicht neu einrichten. Neu: Ein abgelaufener
  oder widerrufener Token verschwindet 30 Tage nach seinem Ende aus der Liste; jedes Ergebnis kommt als fremde Daten markiert an.
- Live prüfen: Einstellungen, Bereich MCP: Schalter, Token mit Platzhaltern erstellen, Token mit echten Daten (Kästchen nötig),
  Liste, Widerrufen; ein verbundenes Werkzeug (Claude Code oder Ratio) listet die Werkzeuge und ruft eines auf. Ratio meldet die
  Auditus-Werkzeuge einmal als geändert (neue Hinweise «nicht destruktiv», «idempotent»): dort einmal neu freigeben.
- Dodi: ja, Wissenstext `ExternalAiTools` (Token statt Schlüssel, Bestätigung, Liste, 30 Tage) ist angepasst.
- Technical: Auditus' own token store, sign-in handler, throttle, rate limiter, endpoint handlers and key dialog replaced by the MCP
  area of CogiArt.Common (`AuditusMcpSetup`); Auditus keeps its tools (tool source over the read skills), resources, masking, call
  gate, timeout, call log (SDK request filters) and main switch (moved to `api/mcp-access`). New library extension points (result
  limit, tool source, confirm scopes, call counter). Migration `LibraryMcpTokens` converts the table in place (scope from masking).

### 2026-12-18: outbound HTTP clients keep no cookies

- Für dich: Auditus schickt einem Dienst (KI-Anbieter, Microsoft, Slack, Sprachdienst) kein Cookie mehr zurück, das dieser bei einer
  früheren Antwort gesetzt hat. So kann ein Anbieter Auditus' Anfragen nicht über ein Cookie verknüpfen oder einen Zustand
  unterschieben. Bedienung und Einstellungen bleiben gleich.
- Live prüfen: Eine Frage an Dodi, ein Modell-Update beim KI-Anbieter, eine Spracheingabe; falls eingerichtet ein Abruf von Slack
  oder Microsoft 365.
- Dodi: nicht nötig (keine sichtbare Änderung).
- Technical: `UseCookies = false` on the primary handlers of the Graph, Microsoft sign-in, Slack and all LLM clients (stored
  endpoint and discovery); the library's `local-stt` and `local-cleanup` clients get it through `CommonSpeechHttpClients` after
  `AddCogiArtCommon` (CogiArt.Common itself still registers them with cookies; fix belongs in the library). Guard
  `OutboundHttpClientCookieGuardTests` resolves the handler of every named client of the running application in the local and the
  internet mode.

### 2026-12-18: Qwen Cloud preset on the Token Plan address

- Für dich: Qwen Cloud ist jetzt mit der Token-Plan-Adresse voreingestellt. Hatte deine Installation bei Qwen Cloud noch die frühere
  Voreinstellung (Pay-as-you-go), bekommt sie mit dem Update die Token-Plan-Adresse; eine selbst eingetragene Adresse bleibt. Wer einen
  Pay-as-you-go-Schlüssel nutzt, trägt die Pay-as-you-go-Adresse mit dem Stift beim Anbieter ein.
- Live prüfen: Einstellungen, KI-Anbieter, Qwen Cloud zeigt `https://token-plan.maas.qwencloudapi.com/compatible-mode/v1/`.
- Dodi: weiss es (Wissen `AiProvidersAndModels.md`).
- Technical: `KnownLlmProviderCatalog.QwenCloudEndpoint` is the Token Plan endpoint; migration `QwenTokenPlanPreset` updates
  `llm_provider_setting.base_url` of `qwen` only where it equals the former pay-as-you-go preset address (Down is a no-op).

### 2026-12-18: CogiArt.Common, hosting guards on per setup

- Für dich: Auf dem Büro-PC, im lokalen Netz und auf dem Firmenserver prüft jetzt zusätzlich die gemeinsame Bibliothek jede Anfrage:
  Nur die eigenen Adressnamen werden angenommen, und Änderungen mit deiner Anmeldung kommen nur noch von Auditus' eigener Seite.
  Bedienung, Browser-Erweiterung und Einstellungen bleiben gleich. Neu: Wer Auditus im lokalen Netz betreibt, muss in `AllowedHosts`
  jeden Namen und jede Adresse einzeln eintragen (ohne `*`, ohne Port), sonst startet Auditus nicht und sagt, welche Einstellung fehlt.
  Der Server im Internet bleibt genau wie bisher.
- Live prüfen: Büro-PC: anmelden, eine Änderung speichern, ein Eintrag aus der Browser-Erweiterung, Aufruf über `localhost`. Firmenserver
  (falls vorhanden): anmelden und speichern über `https://<öffentlicher Name>`, ein Eintrag aus der Erweiterung.
- Dodi: nicht nötig (für Anwender ändert sich nur der Fehlerfall einer falschen Netz-Einstellung, und der steht in der Startmeldung).
- Technical: `AuditusHostingProfile` derives the library's local-mode options per setup (owner's computer, local network, company
  server; native server unchanged); extension origins without cookie, session and passkey cookies declared, `/mcp` exempt, the UI's
  development server only in Development. Details in `docs/klacks-divergences.md`, "Hosting guards on per setup".

### 2026-12-18: CogiArt.Common, new pin `2384c72` (hosting, MCP, installation key, D1, D2)

- Für dich: In einer funktionierenden Installation ändert sich nichts (Server, Firmenserver, Büro-PC, lokales Netz und die
  Browser-Erweiterung laufen wie bisher; die neuen Schutzregeln der Bibliothek für den Betrieb sind in Auditus bewusst aus, Auditus'
  eigene gelten weiter; überholt durch den Eintrag "hosting guards on per setup" oben). Neu nur im Fehlerfall auf dem Firmenserver: Fehlt dort ein gewähltes Sprachmodell, sagt Auditus, dass nur
  der Admin-Schlüssel des Sprachdienstes es installieren kann, statt endlos neu zu versuchen.
- Live prüfen: Anmelden und eine Änderung über `https://<öffentlicher Name>`, ein Eintrag aus der Browser-Erweiterung, eine
  Spracheingabe, ein Wechsel auf Ribbon 1 auf dem nativen Server (das Modell muss sich von selbst installieren).
- Dodi: weiss es (Wissen `SpeechModels.md`: Admin-Schlüssel auf dem Firmenserver).
- Technical: pin `d158698` -> `2384c72`; hosting area local with host filter, Origin rule and LAN refusal switched off (superseded the same day, see above); MCP and LLM
  areas off; the speech key is also the installation key (as before); `errorHandledByApp` marks `RecoveryWayHandledError`; initial
  bundle 1.00 MB (1,003.51 kB, budget warning by 3.51 kB). Details in `docs/klacks-divergences.md`, "Pin 2384c72".

### 2026-12-18: CogiArt.Common, slice 2 (speech API)

- Für dich: Spracherkennung, Namensliste, KI-Korrektur, Glätten, Stimme und das automatische Laden der Sprachmodelle laufen auf
  dem Server jetzt über die gemeinsame Bibliothek CogiArt.Common. Gleiche Einstellungen, gleiche Namensliste, keine
  Datenbank-Änderung. Spürbar neu: Glätten und KI-Korrektur teilen sich zusammen 3 Sekunden statt je 3 Sekunden; ist das Glätten
  langsam, entfällt die Korrektur eher (der Text bleibt dann wie erkannt). Bei einem Cloud-Modell sieht die Korrektur weiterhin nur
  die pseudonymisierten Namen und Adressen.
- Live prüfen: Diktat de/en/fr/it mit KI-Korrektur, ein Eintrag der Namensliste, Glätten an und aus, eine Stimmprobe (klingt sie
  gleich?), auf einem frischen Rechner das automatische Laden der Modelle.
- Dodi: weiss es (Wissen `SpeechNameListAndCorrection.md`, `SpeechCleanup.md`: gemeinsame 3 Sekunden).
- Technical: pin unchanged (`d158698`), library speech area on, LLM area off; no new configuration value (the library's
  `Speech.InstallKey` is not used, see `docs/klacks-divergences.md`); the transcribe answer gains `correction`, the settings answer
  `localModelsAvailable` (both ignored by the UI).

### 2026-12-18: CogiArt.Common, slice 1 (theme, UI language, explanations)

- Für dich: Farbschema, Sprache der Oberfläche und die geöffneten Erklärungen laufen jetzt über die gemeinsame Bibliothek
  CogiArt.Common (wie in Dictor). Sichtbar ändert sich nichts: gleiche Karte in "Mein Profil", gleiche Texte, gleiche gespeicherten
  Werte; deine Wahl auf dem Server und im Browser bleibt erhalten, es gibt keine Datenbank-Änderung.
- Dodi: nichts Neues zu erzählen (sein Wissen zur Notizsprache stimmt weiter).
- Technical: library pinned at `d158698`; its speech and LLM areas are switched off in Auditus; the next deploy must ship the
  submodule at this commit (`deploy.ps1` bundles it as in slice 0).
