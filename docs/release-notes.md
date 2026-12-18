# Release notes

One dated section per deploy, with a short German summary for the owner (plan
`docs/plans/2026-12-17-klacks-common-adoption.md`, decision D6). A change the user sees is also told to Dodi; an entry says so.

## Not yet deployed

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
