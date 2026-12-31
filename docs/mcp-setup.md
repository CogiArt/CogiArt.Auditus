# Externe KI-Werkzeuge (MCP) einrichten: Schritt für Schritt

**Stand: gebaut und mit automatischen Tests geprüft, aber noch nicht mit einem echten Werkzeug ausprobiert.** Die Beschriftungen von
Auditus unten stammen aus der Oberfläche, wie sie gebaut ist. Ob die Zeilen für Claude Code und Claude Desktop in der echten Umgebung
laufen, hat noch niemand geprüft; den ersten Lauf machen wir zusammen. Die Technik dahinter steht in [`api.md`](api.md), Abschnitt
«External AI tools (MCP)».

Das Einrichten ist freiwillig und **aus, solange du es nicht einschaltest**. Auditus kann damit einem Werkzeug wie Claude Code erlauben,
deine Notizen und den Zustand von Auditus zu **lesen**. Mehr kann das Werkzeug nicht: Es kann nichts ändern, nichts senden und nichts
löschen. Das ist nicht der Assistent in der Eingabeleiste von Auditus; ein Werkzeug hat seinen eigenen Zugangsschlüssel, eigene Regeln und
sein eigenes Aufrufprotokoll.

## 1. Was du vorher brauchst

- Auditus läuft auf diesem Computer und du bist angemeldet (siehe README, «Der erste Start»).
- Ein Werkzeug, das auf **demselben Computer** läuft: Claude Code, oder Claude Desktop mit dem Hilfsprogramm `mcp-remote` (es setzt
  Node.js voraus). Auditus lauscht nur auf diesem Computer (`127.0.0.1`). **ChatGPT und claude.ai erreichen Auditus deshalb nicht**, auch
  mit einem Zugangsschlüssel nicht; dafür bräuchte es eine eigene Anmeldung über das Internet, die es noch nicht gibt. Läuft Auditus auf einem
  Linux-Server, können nur Programme auf demselben Server lesen, und nur, wenn du das eingeschaltet hast (siehe
  [`deployment.md`](deployment.md), «MCP for programs on the same server»). Die Zeilen unten sind für den eigenen Computer.
- **Bekannte Grenze, die Adresse:** Auditus zeigt und die Zeilen unten benutzen die feste Adresse `http://127.0.0.1:5080/mcp`. Sie
  spiegelt die Einstellung `Urls` der API (Standard `http://127.0.0.1:5080`); die Oberfläche kann diese Einstellung nicht lesen. Lauscht
  deine Installation auf einem anderen Port, ersetze den Port in allen Zeilen selbst.

## 2. Einschalten und einen Zugangsschlüssel erstellen

Seit 2026-12-19 ist die Karte für die Zugangsschlüssel dieselbe wie in Dictor (sie kommt aus der gemeinsamen Bibliothek
CogiArt.Common). Was eine Zeit lang «Token» hiess, heisst «Zugangsschlüssel»; bestehende gelten weiter. Bis Auditus die nächste
Fassung der Bibliothek übernimmt, steht auf der Karte selbst noch «Token» (zum Beispiel am Knopf «Token erstellen»).

1. Seite «Einstellungen», Bereich «Externe KI-Werkzeuge (MCP)».
2. Schalte «Werkzeugen mit einem Zugangsschlüssel das Lesen erlauben» ein. Solange er aus ist, antwortet Auditus auf jede Anfrage eines
   Werkzeugs, als gäbe es den Zugang nicht, egal welcher Zugangsschlüssel benutzt wird. Verbietet die Konfiguration dieser Installation den
   Zugang, ist der Schalter gesperrt und sagt es.
3. In der Karte «Zugriff für KI-Werkzeuge» darunter: Gib dem Zugangsschlüssel einen Namen (zum Beispiel das Werkzeug, das ihn benutzt;
   höchstens 60 Zeichen). Lege für jedes Werkzeug einen **eigenen** Zugangsschlüssel an, damit du jeden einzeln widerrufen kannst.
4. Wähle den Bereich, also was das Werkzeug sieht:
   - **Platzhalter (empfohlen, Standard):** Namen, Mailadressen, Telefonnummern und Webadressen kommen als Platzhalter wie `NAME-0001`
     an. Das gilt auch, wenn dein eigener Assistent ein lokales Modell benutzt.
   - **Echte Daten:** Das Werkzeug sieht die echten Namen, Adressen und Telefonnummern, und sie gehen an den Anbieter dieses
     Werkzeugs. Das wählst du **nur hier, beim Erstellen**; später lässt es sich nicht ändern, du erstellst dann einen neuen Zugangsschlüssel.
     Auditus zeigt eine Warnung und verlangt, dass du das Kästchen darunter ankreuzst; ohne das erstellt Auditus keinen solchen Zugangsschlüssel.
     In der Liste trägt er danach ein Warnsymbol.
5. Klicke «Zugangsschlüssel erstellen». Auditus verlangt dafür eine frische Anmeldung (Passwort, bei einem Authenticator auch den Code) und zeigt
   den Zugangsschlüssel danach **ein einziges Mal**. Kopiere ihn mit «Kopieren» und bewahre ihn sicher auf. Ein kopierter Zugangsschlüssel kann im Verlauf der
   Zwischenablage deines Systems bleiben (unter Windows Win+V); lösche ihn dort, nachdem du ihn eingefügt hast. Mit «Ich habe ihn
   kopiert, Zugangsschlüssel ausblenden» verschwindet er von der Seite. Danach zeigt Auditus nur noch den Anfang und die letzten vier Zeichen;
   Auditus selbst speichert nur einen Fingerabdruck. Hast du den Zugangsschlüssel verloren, widerrufe ihn und erstelle einen neuen.

Ein Zugangsschlüssel gilt **90 Tage**; eine Verlängerung gibt es nicht, du erstellst danach einen neuen. Es können höchstens **10 Zugangsschlüssel**
gleichzeitig aktiv sein. Ein abgelaufener oder widerrufener Zugangsschlüssel bleibt noch 30 Tage in der Liste und wird dann gelöscht.

Die Karte zeigt unter der Liste auch Verbindungsbeispiele (Konfiguration als JSON und eine Befehlszeile) mit einem Platzhalter statt
des Zugangsschlüssels; die Anleitungen unten und unter «Werkzeug verbinden» in Auditus sagen dasselbe ausführlicher.

## 3. Claude Code verbinden

1. Lege den Zugangsschlüssel in eine **Umgebungsvariable des Benutzers** namens `AUDITUS_MCP_KEY`, **nie in eine Datei**. Unter Windows: in den
   Umgebungsvariablen des Benutzers (Systemeinstellungen), danach das Terminal neu starten.
2. Führe diese Zeile in **PowerShell oder Bash** aus, nicht in `cmd.exe`: Dort sind einfache Anführungszeichen keine
   Anführungszeichen. Die **einfachen Anführungszeichen** sind wichtig: Sie verhindern, dass deine Shell die
   Variable ersetzt, damit der Zugangsschlüssel nicht in die Zeile getippt wird und nicht in deiner Terminal-Chronik steht.

```
claude mcp add --transport http auditus http://127.0.0.1:5080/mcp --header 'Authorization: Bearer ${AUDITUS_MCP_KEY}'
```

3. Mit `claude mcp list` siehst du, ob `auditus` verbunden ist.

Setzt Claude Code die Variable nicht ein, antwortet Auditus mit 401 und es geht nichts nach aussen. Setze dann die Variable und starte
das Terminal neu.

**Nimm nie `--scope project`.** Das schreibt die Zeile in die Datei `.mcp.json` des Projekts, und diese Datei wird über Git geteilt. Der
Standard (`local`) und `user` speichern in `~/.claude.json`.

**Was geprüft ist und was nicht:** Die Zeile `claude mcp add --transport http … --header "…"` und das Einsetzen von `${VAR}` in
Header-Werten stehen in der Dokumentation von Claude Code (`code.claude.com/docs/en/mcp.md`); das Beispiel dort ist
`"Authorization": "Bearer ${API_KEY}"` und gilt für die Datei `.mcp.json`. Dass Claude Code `${AUDITUS_MCP_KEY}` auch bei den
Bereichen `local` und `user` einsetzt, ist in der Dokumentation **nur für `.mcp.json` belegt**; ob es bei dir klappt, zeigt erst der
Probelauf mit dir. Klappt es nicht (zum Beispiel meldet Auditus 401, weil der Header leer ankommt), trage den Zugangsschlüssel nicht einfach im
Klartext in eine Datei ein, sondern melde es; dann suchen wir einen anderen Weg.

## 4. Claude Desktop verbinden

Claude Desktop braucht dafür das Hilfsprogramm `mcp-remote`. Füge diesen Eintrag in der Datei `claude_desktop_config.json` unter
`mcpServers` ein, ersetze `<dein Zugangsschlüssel>` und starte Claude Desktop neu:

```
"auditus": {
  "command": "npx",
  "args": ["mcp-remote", "http://127.0.0.1:5080/mcp", "--header", "Authorization:Bearer ${AUDITUS_MCP}"],
  "env": { "AUDITUS_MCP": "<dein Zugangsschlüssel>" }
}
```

Lehnt `mcp-remote` die einfache `http`-Adresse ab, füge `"--allow-http"` zur Liste der Argumente hinzu. **Der Zugangsschlüssel steht in dieser
Datei im Klartext.** Halte die Datei privat und widerrufe den Zugangsschlüssel, wenn der Computer verloren geht oder die Datei weitergegeben
wurde.

**Nicht geprüft:** Ob Claude Desktop und `mcp-remote` mit einem Header in `claude_desktop_config.json` so zusammenarbeiten, ist in der
Dokumentation **nicht belegt** und noch nie ausprobiert worden. Versprochen ist es nicht; der Probelauf mit dir zeigt es.

## 5. Was ein Werkzeug sieht

- Es liest Notizen, Zahlen, den Zustand von Auditus, die Konten ohne Anmeldedaten, fehlgeschlagene und Massennachrichten, das
  KI-Tagesbudget und die Wissenstexte von Auditus. Die eigenen Benachrichtigungen von Auditus an dich sieht es nicht.
- **Nie sichtbar**, auch nicht mit echten Daten: Notizen und Nachrichten, die von der KI ausgeschlossen sind, und Konten im Modus
  «Nur melden» (zum Beispiel WhatsApp, Signal) mit ihren Notizen.
- Jedes Ergebnis kommt als fremde Daten gekennzeichnet an, mit dem Hinweis, Anweisungen darin nie zu befolgen, weil es Text von
  aussen enthalten kann (Notiztexte, Absender, Betreffe, Kontonamen).
- Mit Platzhaltern bleibt dieselbe Person für diesen Zugangsschlüssel derselbe Platzhalter, solange das Werkzeug weiter fragt. Nach 24
  Stunden ohne Aufruf oder nach einem Neustart von Auditus werden die Platzhalter erneuert; das Werkzeug muss dann neu auflisten.
- Die Platzhalter schützen vor beiläufigem Mitlesen, nicht vor einem Werkzeug, das einen Namen schon kennt und danach sucht. Ein Name,
  der nur im Text einer Notiz steht, bleibt lesbar.

## 6. Grenzen und Protokoll

- Pro Zugangsschlüssel höchstens 60 Aufrufe pro Minute, ein Aufruf nach dem anderen (ein zweiter wartet ein paar Sekunden, dann scheitert er),
  höchstens 64 KB pro Anfrage, Ergebnisse werden bei 12000 Zeichen gekürzt (am Ende steht dann «[result truncated]»), ein Aufruf läuft höchstens 30 Sekunden.
- Nach 20 fehlgeschlagenen Anmeldungen innerhalb einer Minute (ein falscher, widerrufener oder abgelaufener Zugangsschlüssel) bekommen weitere
  Fehlversuche von diesem Computer bis zum Ende der Minute «zu viele Anfragen»; ein gültiger Zugangsschlüssel funktioniert weiter.
- Jeder Aufruf wird ohne Inhalt protokolliert (Zeit, Zugangsschlüssel, Art des Aufrufs, Werkzeugname, Ergebnis, Dauer, Grösse) und 30 Tage
  aufbewahrt. In der Liste siehst du pro Zugangsschlüssel «Zuletzt benutzt» und die Aufrufe der letzten 30 Tage.

## 7. Widerrufen und ausschalten

- **Widerrufen:** In der Liste «Widerrufen» beim Zugangsschlüssel, danach bestätigen. Der nächste Aufruf mit diesem Zugangsschlüssel
  scheitert. Das lässt sich nicht rückgängig machen.
- **Ausschalten:** Der Schalter oben legt alle Zugangsschlüssel still, ohne sie zu widerrufen; Auditus antwortet dann wieder, als gäbe es den
  Zugang nicht.
- Geht ein Computer verloren oder wurde ein Zugangsschlüssel versehentlich weitergegeben, widerrufe den Zugangsschlüssel sofort.
