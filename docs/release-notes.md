# Release notes

One dated section per deploy, with a short German summary for the owner (plan
`docs/plans/2026-12-17-klacks-common-adoption.md`, decision D6). A change the user sees is also told to Dodi; an entry says so.

## Not yet deployed

### 2026-12-18: Klacks.Common, slice 1 (theme, UI language, explanations)

- Für dich: Farbschema, Sprache der Oberfläche und die geöffneten Erklärungen laufen jetzt über die gemeinsame Bibliothek
  Klacks.Common (wie in Pennino). Sichtbar ändert sich nichts: gleiche Karte in "Mein Profil", gleiche Texte, gleiche gespeicherten
  Werte; deine Wahl auf dem Server und im Browser bleibt erhalten, es gibt keine Datenbank-Änderung.
- Dodi: nichts Neues zu erzählen (sein Wissen zur Notizsprache stimmt weiter).
- Technical: library pinned at `d158698`; its speech and LLM areas are switched off in Distill; the next deploy must ship the
  submodule at this commit (`deploy.ps1` bundles it as in slice 0).
