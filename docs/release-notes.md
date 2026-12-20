# Release notes

One dated section per deploy, with a short German summary for the owner (plan
`docs/plans/2026-12-17-klacks-common-adoption.md`, decision D6). A change the user sees is also told to Dodi; an entry says so.

## Not yet deployed

### 2026-12-20: assistant bar on the shared bar frame (D2)

- Für dich: Die Eingabeleiste von Dodi sitzt jetzt im gemeinsamen Leistenrahmen, wie in Pennino. Was du siehst: links ein türkiser
  Streifen mit einem Ohr-Symbol (Dodi hört zu); der Name der Leiste für Screenreader und Tooltip lautet «Assistent: Dodi». Hat die
  KI-Korrektur einen erkannten Text nicht erreicht, steht neben dem Mikrofon die Markierung «Nicht korrigiert», bis du den Text
  sendest. Die Beschriftungen des Mikrofons sind jetzt die der Bibliothek: «Sprechen», «Sprechmodus ein», «Sprechmodus aus»,
  «Aufnahme beenden» (Mikrofonpegel: «Mikrofonpegel»); Senden heisst «Senden», Stopp «Stopp». Der Hinweis des Mikrofons (zum Beispiel
  «Es wurde nichts erkannt …») steht in der Zeile selbst, nicht darüber. Esc wirkt nur, wenn der Fokus in der Leiste ist: es bricht
  eine Aufnahme ab, sonst schliesst es Gespräch und Begrüssung; Esc von anderer Stelle der Seite tut nichts. Shift+Enter sendet nicht
  (ebenso Strg-, Alt- oder Meta-Enter); nur Enter ohne Zusatztaste sendet. Das war mit Angulars `keydown.enter` schon vorher so (Wirkung
  aus dem Tastenvergleich von Angular abgeleitet, nicht am alten Stand ausgeführt), neu ist nur, dass es getestet ist. Was fehlt
  (Lücke der Bibliothek, bewusst offen): Beim Mithören für das Unterbrechen (Barge-in) zeigt das Mikrofon keinen eigenen Ton und
  keine Beschriftung; beim Öffnen des Mikrofons und beim Erkennen der Sprache gibt es keinen Spinner und das Symbol bleibt klickbar
  (der Klick wird ignoriert); während eine Antwort läuft, ist das Mikrofon nicht mehr abgeschaltet, ein Klick schaltet den Sprechmodus.
- Live prüfen: Leiste sehen (Streifen, Ohr, Tooltip «Assistent: Dodi»); Sprechmodus ein-/ausschalten (Beschriftung wechselt); Leertaste
  halten, sprechen, loslassen; Aufnahme mit Esc abbrechen; Text mit Zeitüberschreitung der KI-Korrektur: Markierung «Nicht korrigiert»
  erscheint und verschwindet nach dem Senden; Shift+Enter sendet nicht; Unterbrechen nur live prüfbar; Handy: Symbol nimmt selbst auf.
- Dodi: ja, Wissenstext `MicrophoneInput` (neue Beschriftungen und Markierung, Esc, Hinweis in der Zeile; Lücken kein Thema für Nutzer).
- Technical: `AssistantBarComponent` renders `kc-bar` (role listen, own grip, fold, hint, field actions and transcript projected;
  `showGrip`, `showFold`, `showConversation` and `ownSpeechMessage` off); the own send/stop/microphone/meter markup and styles and the
  keys `assistant.send`, `assistant.stop` and `assistant.microphone.{level,listening,sending,start,starting,stop,talk-mode-*}` are
  deleted; the app catalogues word `bar.label` ("Dodi", the app wins over the library default); `.kc-bar-microphone` is one constant
  (`ASSISTANT_BAR_MICROPHONE_SELECTOR`); `--kcRoleStripeListen` in `standard-tokens.scss`; `.shell-main` bottom padding recomputed (16 + 38 + 32 = 86px, `docs/style-tokens.md`).
  Library gaps: `docs/klacks-divergences.md`, section "Library gaps found in D2". No API, database or storage-key change.

### 2026-12-20: speech on the controllers of Klacks.Common (D0)

- Für dich: Mikrofon, Leertaste, Vorlesen und die vier Karten im Bereich «Sprache» (Spracherkennung, Sprachausgabe, Namensliste,
  Mikrofon & Spracherkennung Test) laufen jetzt auf der gemeinsamen Bibliothek, wie in Pennino. Bedienung und gespeicherte
  Einstellungen (Mikrofon, Sprechpause, Unterbrechen, Sprechmodus) bleiben. Was sich ändert: Eine Aufnahme stoppt immer zuerst die
  vorgelesene Antwort. Antwortet der lokale Sprachdienst nicht, sagt die Leiste das mit dem Knopf «Modell wählen» (öffnet die
  Spracheinstellungen); es schaltet nie von selbst um. Mit der Leertaste wird das Feld nur noch zurückgesetzt, wenn du zwischendurch
  nichts getippt und den Cursor nicht bewegt hast. Kann die Stimme nicht sprechen, bleibt die Antwort Text und ein stiller Hinweis
  nennt den Grund, einmal pro Sitzung. Beim Speichern der Spracheinstellungen erscheint kein Hinweis «Gespeichert» mehr (die
  Bibliothek kennt ihn nicht). Einmalig: Die aufgeklappten Erklärungen der Sprachkarten (Ids mit neuem Präfix `kc-`) sind danach
  alle wieder zugeklappt; alle anderen Erklärungen behalten ihren Zustand. Die Karten behalten Lautsprecher und Erklär-Symbol.
- Live prüfen: Echtes Mikrofon (Chrome oder Edge): Symbol anklicken, sprechen, Text erscheint; Leertaste halten in leerem Feld und
  in einem Feld mit Text (das Leerzeichen wird zurückgenommen, nur wenn nichts getippt wurde); Aufnahme während einer vorgelesenen Antwort
  (Stimme stoppt zuerst); Unterbrechen beim Sprechen (Barge-in) nur live prüfbar; Handy: Symbol nimmt selbst auf; Mikrofontest-Karte
  (Prüfung, Aufnahme, Wiedergabe) und Namensliste; ohne laufenden Sprachdienst der Hinweis mit «Modell wählen».
- Dodi: ja, Wissenstext `MicrophoneInput` (Aufnahme stoppt die Stimme zuerst, Hinweis «Modell wählen», Leertaste nur bei
  unverändertem Feld).
- Technical: `AssistantMicrophoneService`, the local audio capture, playback queue, speech preferences, the four card pages and
  their data services (139 files with specs and templates) are deleted; the bar provides the library's `SpeechInputController`
  (`kcHoldToTalk`, `kc-speech-local-unreachable-hint`), `AssistantSpeechService` is a thin facade over `SpeechOutputController`, the cards
  are the library's `kc-speech-*-card` components, `KC_SPEECH_SETTINGS_OPENER` navigates to `/settings#speech`, the seven pseudonym
  token prefixes are `spokenTokenPrefixes`. New `ExplanationExtrasComponent` (config `explanationExtras`) gives the library's
  explanations Distill's speaker and explain icon. No API, database or storage-key change.
  The initial budget warning in `angular.json` is raised from 1.00 MB to 1.05 MB (shared speech code of D0 plus app growth, about 18 kB, no
  defect); the 1.5 MB error limit stays.

### 2026-12-19: external AI tools (MCP) on Klacks.Common

- Für dich: Die Karte «Externe KI-Werkzeuge (MCP)» sieht jetzt aus und funktioniert wie in Pennino. Statt «Schlüssel» heisst es
  «Token»; du erstellst ihn direkt in der Karte (Name, Bereich «Platzhalter» oder «Echte Daten»), ohne eigenen Dialog. «Echte Daten»
  verlangt weiterhin ein angekreuztes Kästchen, die Liste zeigt Warnsymbol und Aufrufe der letzten 30 Tage wie bisher. Deine
  bestehenden Schlüssel funktionieren als Token weiter, angeschlossene Werkzeuge musst du nicht neu einrichten. Neu: Ein abgelaufener
  oder widerrufener Token verschwindet 30 Tage nach seinem Ende aus der Liste; jedes Ergebnis kommt als fremde Daten markiert an.
- Live prüfen: Einstellungen, Bereich MCP: Schalter, Token mit Platzhaltern erstellen, Token mit echten Daten (Kästchen nötig),
  Liste, Widerrufen; ein verbundenes Werkzeug (Claude Code oder Regista) listet die Werkzeuge und ruft eines auf. Regista meldet die
  Distill-Werkzeuge einmal als geändert (neue Hinweise «nicht destruktiv», «idempotent»): dort einmal neu freigeben.
- Dodi: ja, Wissenstext `ExternalAiTools` (Token statt Schlüssel, Bestätigung, Liste, 30 Tage) ist angepasst.
- Technical: Distill's own token store, sign-in handler, throttle, rate limiter, endpoint handlers and key dialog replaced by the MCP
  area of Klacks.Common (`DistillMcpSetup`); Distill keeps its tools (tool source over the read skills), resources, masking, call
  gate, timeout, call log (SDK request filters) and main switch (moved to `api/mcp-access`). New library extension points (result
  limit, tool source, confirm scopes, call counter). Migration `LibraryMcpTokens` converts the table in place (scope from masking).

### 2026-12-18: outbound HTTP clients keep no cookies

- Für dich: Distill schickt einem Dienst (KI-Anbieter, Microsoft, Slack, Sprachdienst) kein Cookie mehr zurück, das dieser bei einer
  früheren Antwort gesetzt hat. So kann ein Anbieter Distills Anfragen nicht über ein Cookie verknüpfen oder einen Zustand
  unterschieben. Bedienung und Einstellungen bleiben gleich.
- Live prüfen: Eine Frage an Dodi, ein Modell-Update beim KI-Anbieter, eine Spracheingabe; falls eingerichtet ein Abruf von Slack
  oder Microsoft 365.
- Dodi: nicht nötig (keine sichtbare Änderung).
- Technical: `UseCookies = false` on the primary handlers of the Graph, Microsoft sign-in, Slack and all LLM clients (stored
  endpoint and discovery); the library's `local-stt` and `local-cleanup` clients get it through `CommonSpeechHttpClients` after
  `AddKlacksCommon` (Klacks.Common itself still registers them with cookies; fix belongs in the library). Guard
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

### 2026-12-18: Klacks.Common, hosting guards on per setup

- Für dich: Auf dem Büro-PC, im lokalen Netz und auf dem Firmenserver prüft jetzt zusätzlich die gemeinsame Bibliothek jede Anfrage:
  Nur die eigenen Adressnamen werden angenommen, und Änderungen mit deiner Anmeldung kommen nur noch von Distills eigener Seite.
  Bedienung, Browser-Erweiterung und Einstellungen bleiben gleich. Neu: Wer Distill im lokalen Netz betreibt, muss in `AllowedHosts`
  jeden Namen und jede Adresse einzeln eintragen (ohne `*`, ohne Port), sonst startet Distill nicht und sagt, welche Einstellung fehlt.
  Der Server im Internet bleibt genau wie bisher.
- Live prüfen: Büro-PC: anmelden, eine Änderung speichern, ein Eintrag aus der Browser-Erweiterung, Aufruf über `localhost`. Firmenserver
  (falls vorhanden): anmelden und speichern über `https://<öffentlicher Name>`, ein Eintrag aus der Erweiterung.
- Dodi: nicht nötig (für Anwender ändert sich nur der Fehlerfall einer falschen Netz-Einstellung, und der steht in der Startmeldung).
- Technical: `DistillHostingProfile` derives the library's local-mode options per setup (owner's computer, local network, company
  server; native server unchanged); extension origins without cookie, session and passkey cookies declared, `/mcp` exempt, the UI's
  development server only in Development. Details in `docs/klacks-divergences.md`, "Hosting guards on per setup".

### 2026-12-18: Klacks.Common, new pin `2384c72` (hosting, MCP, installation key, D1, D2)

- Für dich: In einer funktionierenden Installation ändert sich nichts (Server, Firmenserver, Büro-PC, lokales Netz und die
  Browser-Erweiterung laufen wie bisher; die neuen Schutzregeln der Bibliothek für den Betrieb sind in Distill bewusst aus, Distills
  eigene gelten weiter; überholt durch den Eintrag "hosting guards on per setup" oben). Neu nur im Fehlerfall auf dem Firmenserver: Fehlt dort ein gewähltes Sprachmodell, sagt Distill, dass nur
  der Admin-Schlüssel des Sprachdienstes es installieren kann, statt endlos neu zu versuchen.
- Live prüfen: Anmelden und eine Änderung über `https://<öffentlicher Name>`, ein Eintrag aus der Browser-Erweiterung, eine
  Spracheingabe, ein Wechsel auf Ribbon 1 auf dem nativen Server (das Modell muss sich von selbst installieren).
- Dodi: weiss es (Wissen `SpeechModels.md`: Admin-Schlüssel auf dem Firmenserver).
- Technical: pin `d158698` -> `2384c72`; hosting area local with host filter, Origin rule and LAN refusal switched off (superseded the same day, see above); MCP and LLM
  areas off; the speech key is also the installation key (as before); `errorHandledByApp` marks `RecoveryWayHandledError`; initial
  bundle 1.00 MB (1,003.51 kB, budget warning by 3.51 kB). Details in `docs/klacks-divergences.md`, "Pin 2384c72".

### 2026-12-18: Klacks.Common, slice 2 (speech API)

- Für dich: Spracherkennung, Namensliste, KI-Korrektur, Glätten, Stimme und das automatische Laden der Sprachmodelle laufen auf
  dem Server jetzt über die gemeinsame Bibliothek Klacks.Common. Gleiche Einstellungen, gleiche Namensliste, keine
  Datenbank-Änderung. Spürbar neu: Glätten und KI-Korrektur teilen sich zusammen 3 Sekunden statt je 3 Sekunden; ist das Glätten
  langsam, entfällt die Korrektur eher (der Text bleibt dann wie erkannt). Bei einem Cloud-Modell sieht die Korrektur weiterhin nur
  die pseudonymisierten Namen und Adressen.
- Live prüfen: Diktat de/en/fr/it mit KI-Korrektur, ein Eintrag der Namensliste, Glätten an und aus, eine Stimmprobe (klingt sie
  gleich?), auf einem frischen Rechner das automatische Laden der Modelle.
- Dodi: weiss es (Wissen `SpeechNameListAndCorrection.md`, `SpeechCleanup.md`: gemeinsame 3 Sekunden).
- Technical: pin unchanged (`d158698`), library speech area on, LLM area off; no new configuration value (the library's
  `Speech.InstallKey` is not used, see `docs/klacks-divergences.md`); the transcribe answer gains `correction`, the settings answer
  `localModelsAvailable` (both ignored by the UI).

### 2026-12-18: Klacks.Common, slice 1 (theme, UI language, explanations)

- Für dich: Farbschema, Sprache der Oberfläche und die geöffneten Erklärungen laufen jetzt über die gemeinsame Bibliothek
  Klacks.Common (wie in Pennino). Sichtbar ändert sich nichts: gleiche Karte in "Mein Profil", gleiche Texte, gleiche gespeicherten
  Werte; deine Wahl auf dem Server und im Browser bleibt erhalten, es gibt keine Datenbank-Änderung.
- Dodi: nichts Neues zu erzählen (sein Wissen zur Notizsprache stimmt weiter).
- Technical: library pinned at `d158698`; its speech and LLM areas are switched off in Distill; the next deploy must ship the
  submodule at this commit (`deploy.ps1` bundles it as in slice 0).
