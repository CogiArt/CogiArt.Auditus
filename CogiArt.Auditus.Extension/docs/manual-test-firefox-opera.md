# Kanal-Tresor in Firefox und Opera prüfen (Anleitung zum Abhaken)

Diese Anleitung ist für dich als Owner. Du brauchst keine Technik-Kenntnisse, nur Auditus (angemeldet) und den Browser, den du prüfen
willst. Plane pro Browser etwa 15 Minuten ein. Wichtig: Diese Version braucht auch einen **aktualisierten Auditus** (der Server muss
Firefox-Erweiterungen annehmen). Mit dem alten Auditus scheitert in Firefox schon das Koppeln mit «Das hat nicht geklappt. Bitte erneut versuchen.»

## Was du vorher brauchst

- Die Erweiterung als ZIP-Datei: in Auditus unter Einstellungen, Karte «Kanal-Tresor», Aufklapper «Erweiterung beschaffen», Symbol
  «Erweiterung herunterladen (ZIP)». Öffne Auditus dafür im Browser, den du prüfst: In Firefox holt das Symbol das Firefox-Paket, in
  Opera das Chromium-Paket (das andere Paket gibt es über den kleinen Link darunter). Entpacke sie in einen Ordner, den du behältst,
  zum Beispiel `C:\Auditus-Tresor`. Firefox lädt das Paket nur vorübergehend über `about:debugging`, bis es ein von Mozilla signiertes
  `.xpi` aus dem Workflow extension-amo-sign gibt.
  (Aus dem Quellcode: im Ordner `CogiArt.Auditus.Extension` `npm ci` und `npm run build`, dann den Ordner `dist` nehmen.)
- Firefox ab Version **153** (Menü ☰, «Hilfe», «Über Firefox» zeigt die Version) bzw. Opera ab Version **107**.
- Eine Test-Anmeldung, die du gefahrlos speichern darfst, zum Beispiel dein GitHub-Konto.

## Teil A: Opera

1. Opera öffnen, in die Adresszeile `opera://extensions` tippen und Enter drücken.
2. Oben rechts den Schalter **Entwicklermodus** einschalten.
3. Auf **Entpackte Erweiterung laden** klicken und den entpackten Ordner wählen (der Ordner, in dem `manifest.json` liegt).
   - Erwartet: Die Karte «Auditus Kanal-Tresor» erscheint, **ohne roten Fehler**. Ein gelber Hinweis wäre zu notieren, ist aber kein
     Abbruchgrund.
4. Das Würfel-Symbol (Erweiterungen) rechts oben anklicken und den Kanal-Tresor anheften. Das Trichter-Symbol von Auditus erscheint.
5. Weiter mit **Teil C** (gleich für beide Browser).

## Teil B: Firefox

1. Firefox öffnen, in die Adresszeile `about:debugging` tippen und Enter drücken.
2. Links auf **Dieser Firefox** klicken.
3. Auf **Temporäres Add-on laden…** klicken und im entpackten Ordner die Datei **`manifest.json`** wählen.
   - Erwartet: «Auditus Kanal-Tresor» steht unter «Temporäre Erweiterungen», ohne roten Fehler. Ein Hinweis zu
     `background.service_worker` ist normal (Firefox nutzt einen anderen Startweg).
4. Das Puzzle-Symbol rechts oben anklicken, beim Kanal-Tresor das Zahnrad, **An Symbolleiste anheften**.
5. Weiter mit **Teil C**.

Gut zu wissen für Firefox:

- Firefox entfernt eine so geladene Erweiterung **beim Schliessen** wieder. Das ist bei unsignierten Erweiterungen immer so. Eine
  dauerhafte Installation braucht ein von Mozilla signiertes Paket: der Workflow «extension-amo-sign» erzeugt es, sobald dein
  AMO-Zugang als GitHub-Secret hinterlegt ist (`docs/channel-vault.md`, «Firefox dauerhaft»).
- Firefox meldet keine Bildschirmsperre. Der Tresor sperrt sich dort nach 15 Minuten ohne Nutzung, nicht sofort beim Sperren des PCs.

## Teil C: Koppeln und Tresor prüfen (beide Browser)

1. **Koppeln vorbereiten.** In Auditus: Einstellungen, Karte «Kanal-Tresor», **Kopplungscode erzeugen**. Auditus zeigt die Adresse
   und einen Code (10 Minuten gültig, einmal nutzbar).
2. **Verwaltungsseite öffnen.** Auf das Trichter-Symbol klicken; im kleinen Fenster das Symbol für die Verwaltungsseite anklicken
   (Tooltip nennt es). Die Verwaltungsseite öffnet sich als eigener Tab. Oben steht «Nicht mit Auditus verbunden».
3. **Name prüfen.**
   - Opera: Im Feld für den Namen dieses Computers steht ein Vorschlag wie «Opera · Windows · x86-64» (bei einem ARM-PC «arm64»).
     Notiere ihn und ersetze ihn durch einen eigenen Namen, zum Beispiel «Büro-PC Opera».
   - Firefox: Das Feld ist **leer**, das ist gewollt (Firefox schickt nichts über Browser und Computer). Tippe einen eigenen Namen ein,
     zum Beispiel «Büro-PC Firefox».
4. **Verbinden.** Adresse und Code aus Auditus einfügen (Kopier-Symbole in Auditus), dann das Ketten-Symbol **Verbinden** klicken.
   Der Browser fragt nach der Erlaubnis für die Auditus-Adresse: **Erlauben**.
   - Erwartet: «Mit Auditus verbunden». In Auditus erscheint der Browser in der Liste «Gekoppelte Browser» mit deinem Namen. Bei
     Firefox steht dort nur dein Name, ohne Betriebssystem und Prozessor.
   - Falls in Firefox «Das hat nicht geklappt» kommt: vermutlich ist Auditus noch nicht aktualisiert. Abbrechen und mir melden.
5. **Tresor-Passwort setzen** (nur beim ersten Browser; mindestens 12 Zeichen). Bei einem weiteren Browser stattdessen das bestehende
   Tresor-Passwort eingeben.
   - Erwartet: «Tresor entsperrt».
6. **Anmeldung speichern.** Plus-Symbol **Anmeldung hinzufügen**, Dienst «GitHub» wählen (die Login-Adresse wird vorgeschlagen),
   Benutzername und Passwort eingeben, speichern. Der Browser fragt nach der Erlaubnis für github.com: **Erlauben**.
   - Erwartet: grüne Bestätigung, die Anmeldung steht in der Liste (ohne Passwort).
7. **Ausfüllen per Klick.** Einen neuen Tab mit `https://github.com/login` öffnen, dann auf das Trichter-Symbol klicken und **Diesen
   Tab ausfüllen** wählen (oder Strg+Umschalt+F; auf dem Mac Control+Umschalt+F).
   - Erwartet: Benutzername und Passwort stehen in den Feldern. **Nichts wird abgeschickt**; du klickst «Sign in» selbst (oder nicht).
   - Das Tastenkürzel lässt sich ändern: Opera/Chrome/Edge auf der Erweiterungsseite unter «Tastenkombinationen», Firefox unter
     `about:addons`, Zahnrad, «Tastenkombinationen für Erweiterungen verwalten». Eine schon installierte Erweiterung behält ihr altes
     Kürzel; nach dem Wechsel von Alt+Umschalt+L dort einmal neu setzen oder die Erweiterung entfernen und neu laden.
8. **Öffnen-Link in Auditus.** In Auditus eine Notiz von GitHub suchen und auf ihren Link «Öffnen» klicken.
   - Erwartet: Ein neuer Tab öffnet die Seite. Wenn GitHub die Anmeldung verlangt, füllt der Tresor sie einmal aus.
   - Hast du keine GitHub-Notiz, diesen Schritt überspringen und es notieren.
9. **Sperren.** Auf der Verwaltungsseite das Schloss-Symbol klicken. Dann Schritt 7 wiederholen.
   - Erwartet: Es wird nichts ausgefüllt; das Symbol zeigt «!» bzw. die Meldung, dass der Tresor gesperrt ist.
   - Wenn du eine GitHub-Notiz hast: bei gesperrtem Tresor in Auditus auf «Öffnen» klicken. Erwartet: Der Link öffnet sich trotzdem
     ganz normal (nur ohne Ausfüllen). Öffnet sich gar nichts oder meldet der Browser ein blockiertes Pop-up, notiere das genau.
10. **Entkoppeln prüfen.** In Auditus bei diesem Browser in «Gekoppelte Browser» **Trennen** wählen. Dann auf der Verwaltungsseite der
    Erweiterung die Seite neu laden.
    - Erwartet: Die Erweiterung meldet, dass die Verbindung nicht mehr gilt.

Nur Firefox, zusätzlich:

11. Firefox schliessen und wieder öffnen, die Erweiterung wie in Teil B neu laden und die Verwaltungsseite öffnen. Notiere, ob sie
    noch verbunden ist. Geklärt im Owner-Test 2026-12-16 (Firefox 160/162): die Kopplung bleibt erhalten, die Seite zeigt
    «Tresor gesperrt», neu koppeln ist nicht nötig (die feste Erweiterungs-ID behält den Speicher). Nur das Tresor-Passwort
    eingeben.

## Was du mir zurückmeldest

- Browser und Version, Auditus-Version.
- Pro Schritt: erwartet ja/nein; bei «nein» den genauen Text der Meldung (ein Foto des Bildschirms genügt).
- Den vorgeschlagenen Namen aus Schritt 3 (Opera) bzw. ob das Feld in Firefox leer war.
- Bei Firefox das Ergebnis von Schritt 11.

Bei einem Fehler hilft mir zusätzlich die Konsole der Erweiterung: Opera `opera://extensions`, beim Kanal-Tresor «Service Worker»;
Firefox `about:debugging`, «Dieser Firefox», beim Kanal-Tresor **Untersuchen**. Dort stehen nie Benutzername oder Passwort.
