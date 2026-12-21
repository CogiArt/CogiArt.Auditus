# CogiArt.Auditus.Ui

Angular web UI of CogiArt Auditus, served by the API on its own origin (`http://127.0.0.1:5080`). Licence: AGPL-3.0-only.

- Install: `npm ci`
- Development: start the API, then `npm start` and open `http://localhost:4200` (the dev server forwards `/api` to the API, so the session cookie stays on one origin).
- Production build: `npm run build` first checks the tab icons in `public/` against their generator, then writes into `../CogiArt.Auditus.Api/wwwroot` (git-ignored) and checks the index file against the API's Content-Security-Policy.
- Tab icons: `node scripts/generate-favicons.mjs` draws `public/favicon.svg`, `favicon.ico` (32 px) and `apple-touch-icon.png` (180 px) from the logo paths of `icon-logo.component.ts` (badge like the vault extension icon); run it again after changing the logo, `--check` only compares.
- Staging build: `npm run build:staging` writes into `dist/staging` (git-ignored) and checks that index file; `scripts/start-auditus.ps1` uses it and moves the result into `wwwroot` only after it succeeded, because the Angular builder empties its output folder before it builds.
- Checks: `npx ngc -p tsconfig.app.json --noEmit`, `npx tsc --noEmit -p tsconfig.spec.json`, `npm test`, `npm run lint`.

## Styling rule

Layout (grid, flex, width, height, position) may stay in a component stylesheet. Values of margin, padding, scroll-margin,
scroll-padding, gap, border-spacing, border-radius, border width, outline, box-shadow, text-shadow, font-family, font-size,
letter-spacing, stroke-width, background-image and colours come only from the custom properties in `src/assets/standard-styles/`
(`standard-tokens.scss`, `typography.scss`, `color-themes.scss`); a look used by several components becomes a global class there
(a field error is the global `.field-error` with one `.error-text` per message, a loading line the global `.load-state`, both in
`standard-field-feedback.scss`). Spacing uses the steps of the scale; a `calc()` of tokens is allowed only as
the exception for a rare odd size (owner decision of 2026-12-13). Every `var(--name)` must name a defined custom property: a
token, a Bootstrap variable that `src/styles.scss` or `standard-bootstrap-accents.scss` sets (never another `--bs-*`, those do not
follow the theme), one of the same stylesheet, or one of `FOREIGN_CUSTOM_PROPERTIES` in `src/app/testing/style-tokens.testing.ts`.
Templates have no `style=`, `[ngStyle]` or `[style.*]` (except the named runtime bindings) and components no inline `styles:`.
The guard `src/app/style-tokens-only.guard.spec.ts` enforces it for every file under `src` (the migration ended with package P4
on 2026-12-13, there is no allowlist; only the named exceptions in `src/app/testing/style-tokens.testing.ts`); the final token
list, the snap list and the open points are in [`../docs/style-tokens.md`](../docs/style-tokens.md).

## Command icons

A command is an icon with a tooltip (`appIconCommand`). A symbol that carries a meaning across the app comes from the one
vocabulary `src/app/presentation/shared/icon-command/command-icons.constants.ts`, never straight from FontAwesome: one meaning, one
symbol, and a symbol never stands for two meanings.

| Meaning | Symbol | Used for |
| --- | --- | --- |
| `fetchNow` (`COMMAND_ICON_COMPONENTS`) | the circling arrows of the nav item "Abruf" (`IconRefreshComponent`) | only a command that starts a pass (page "Abruf", "Jetzt abrufen" on the dashboard); a spinner replaces it while the pass runs |
| `lookUp` | magnifying glass | looks something up, changes nothing: search, reload a view or card, "Erneut prüfen", ask again after a connection problem, check an entry, discover providers |
| `restart` | step back to the start | begins a thing again from the beginning: a sign-in or link dialog, a stopped helper program |
| `updateList` | cloud with an arrow down | fetches a current list from a provider ("Modelle aktualisieren") |
| `undo` | arrow turning left | puts an earlier or original value back (undo on an action card, the original text, "Standard verwenden") |

Per-feature `*-icons.constants.ts` files point at the vocabulary for these meanings and keep their other icons. The guard
`src/app/command-icons-vocabulary.guard.spec.ts` allows turning arrows (rotate, sync, redo, undo, repeat, history), the symbols above (also under their FontAwesome alias names) and
`IconRefreshComponent` only in the vocabulary (and the symbol of a pass in its own file and the nav items).

## Manual checks

Real browser behaviour cannot be proven by the unit specs (they check the attributes and the separate hidden identity of the secret fields, not what Chrome or Edge do with them).

- After adding a mailbox with a password and after saving an API key, the browser must not offer to update the saved password of `owner` (the Auditus sign-in).
- After connecting a Slack account and after renewing its key, the browser must not offer to save or update any password; the key field is empty again after every answer.
- Microphone test card (settings, section "Sprache"), in a real browser (the specs use fakes, jsdom has no audio): the permission prompt appears once, the device names appear afterwards, the level meter moves while speaking, the playback is audible, and after leaving the settings page the browser shows no recording indicator any more. In Firefox the recording still works when the microphone does not allow 16 kHz. In Chrome or Edge: with the microphone muted in the Windows sound settings, both the card and the bar say at once that it delivers no sound and send nothing; muting it during a recording ends the recording the same way. With the chosen USB microphone unplugged, the card shows it as "(nicht angeschlossen)" with a hint naming it, the bar records with the default and names it, and with the default also muted the bar shows the one combined text; plugged in again, it is used without choosing it again.
- "Open the original" on a Slack note opens Slack in a new tab; the Auditus tab stays where it was and the new tab gets no referrer (check in the developer tools that `document.referrer` is empty there).
- "Im Original öffnen" on a note of a Microsoft mailbox with "Öffnen in Outlook" set up (the icon button of the card, the same on every tab): a blank tab opens at once and turns into Outlook on the web with exactly that mail; the Auditus tab stays; the new tab has no opener (`window.opener` is `null` in its developer tools) and no referrer. With the pop-up blocker set to block everything, a toast says that the browser blocked the new tab and the icon becomes a plain link: pressing it again opens the mail.
- Settings, section "Konten", Microsoft mailbox: the envelope icon ("Öffnen in Outlook einrichten") opens the code dialog with the explanation of "Read user basic mail"; after entering the code at Microsoft the list shows "Open in Outlook: set up" and the Outlook note button works without any further step. If Microsoft shows `invalid_request` / `redirect_uri` on the first pass, entering the same code again must work. The icon is disabled while the mailbox needs a new sign-in.
- Settings, section "Konten", plus icon, "Mastodon" (needs the owner's own instance, no token is touched by the build or the specs): the three steps read well in all four languages; the instance field refuses `http://`, a port, a path, an IP address, a one-word name and `.local` names with a sentence before anything is sent; the access token field is a password field that the browser does not offer to save; after a refused or an accepted answer it is empty. The rights `read:notifications` and `profile` can be selected and copied. After connecting, the last screen names the account and the instance, and says that Auditus cannot prove that the key only reads when `scopesProven` is false. A note of that account on the notes page and on the dashboard has the open icon on the instance of its account only; whether `/web/statuses/<id>` really opens the post is the open question U6 of the supervised run (the tooltip promises nothing).
- Mastodon account row: instance host shown as text, key icon (highlighted after "Needs reconnecting"), mode icon with the Mastodon sentence, delete text says nothing is deleted at Mastodon and that the application stays in the instance.
- "In Gmail suchen" opens Gmail with a search whose result is the mail; "Postfach öffnen" (GMX, WEB.DE, iCloud) opens only the provider's start page, and its tooltip says so.
- Licence page `/licence` (open without a session; linked from the footer and from the sign-in page): names AGPL-3.0-only, links the source code (a development build links the repository, a release build the tag `v<version>`), the full licence text and the page `/licence/third-party` "Lizenzen der verwendeten Bausteine" (also open without a session). The repository link points to a repository that is still private until the owner makes it public; check all three links in a built and served bundle, also from a deep route such as `/notes`.
- The same small icon sits at the end of each row of "Wichtigste Notizen" on the dashboard (before the arrow to the notes); a row without an open action keeps the empty room of the icon, so no row is shifted against another.

## Note retention hint

The texts that name the 90 days of the note retention (`NOTE_RETENTION_DAYS`) always show the number; they do not know the emergency brake `Auditus:NotePurgeEnabled` (the API does not expose it), so with the purge switched off they are wrong.

## Speech input: microphone test and the section "Sprache"

Since 2026-12-20 (step D0 of the CogiArt.Common adoption) the four cards of the section, the microphone in the assistant bar and the voice are the library's (`@cogiart/common/speech`: `kc-speech-settings-card`, `kc-speech-voice-card`, `kc-speech-glossary-card`, `kc-speech-microphone-test-card`, `SpeechInputController`, `SpeechOutputController`); Auditus words the ten texts of `SPEECH_REQUIRED_APP_KEYS` itself, gives the library its explanation extras (`ExplanationExtrasComponent`: speaker and explain icon) and the opener that navigates to `/settings#speech`. The description below is what the cards do. The card "Mikrofon & Spracherkennung Test" in the settings section "Sprache" (a third card next to "Spracherkennung" and "Sprachausgabe"; it used to be a tile of the profile page) lets the owner choose a microphone (kept in the browser under `auditus.audio-input-device`, its name under `auditus.audio-input-label`; names appear after the microphone was allowed once). A chosen microphone that is unplugged stays chosen: the system default is used meanwhile, the picker shows it as not connected, the card and the assistant bar name it, and it is used again by itself once it is back; only choosing "Systemstandard" forgets the id and the name. A muted microphone (Chrome and Edge report it through `MediaStreamTrack.muted` and the `mute`/`unmute` events; Firefox may not, and the samples are deliberately not checked for silence) ends the recording at once, nothing is sent, and the card and the bar say that the microphone delivers no sound and where the mute may be; with the default standing in for a missing microphone, the bar says both in one text. A browser cannot switch the mute of the system, so Auditus offers no switch and no link to the system settings. The card also lets the owner run a check of four lines (secure context, `getUserMedia`, a real microphone request, the speech recognition from `GET /api/speech/status`), and record at most 5 seconds. The recording is cut to mono 16-bit PCM WAV at 16 kHz (resampled when the browser cannot open a 16 kHz context), checked against the 10 485 760 bytes of the API, sent once to `POST /api/speech/transcribe` in the language of the page, and the returned text is shown. The audio lives in memory only: it is replaced by the next recording and dropped, with the microphone, the timer and the playback, when the card ends, also while the permission prompt is still open. Nothing is written to the browser except the chosen microphone id and its name.

The settings section "Sprache" has these cards side by side (they wrap only in a narrow window and grow with their content): "Spracherkennung" with the switch "Sprache" (off or on), the recognition model (two local ones, and one each of OpenAI, Mistral and Groq once that provider has its key; a warning stays visible while a cloud model is chosen), the speech pause and the state of the service from `GET /api/speech/status`, and "Sprachausgabe", plus the microphone test described above. There is no address, no key and no save button: the API knows the address of Klacks.Stt from its configuration (the start script hands it over), and every change saves itself (a select on change, the slider when it is let go). Without a stored row speech is on with the local Klacks.Stt and answers are read aloud. **Klacks.Stt is not part of Auditus: it has to be installed separately** (see its README; `start-auditus.ps1` starts it together with Auditus when it is set up under `%USERPROFILE%\.klacks\stt\app`); without it the cards say that the speech recognition on this computer is not running and that the Auditus start script starts it.

Content-Security-Policy findings (`SecurityHeaderValues.cs`: `default-src 'self'; script-src 'self'; …`, no `media-src`, no `worker-src`): an `<audio>` element with a blob address is blocked, so the playback uses the Web Audio API (`AudioBufferSourceNode`). An AudioWorklet module is governed by `script-src 'self'`, so a blob or data module is blocked and only a separately served JavaScript file would load; the capture therefore uses a `ScriptProcessorNode` (deprecated, but supported by every current browser and free of an extra script file).

## Assistant bar (the shared bar frame)

Since 2026-12-20 (steps D2 to D6 of the CogiArt.Common adoption) the assistant bar (`presentation/surface/assistant-bar`) sits in the shared bar frame `kc-bar` of `@cogiart/common/bar`. The shared bar is called Ianus (the library's `bar.label`, not overridden); its role in Auditus is named "Auditus" (`assistant.bar.role-name`, all four languages), so the row reads "Ianus, role Auditus" (the library's pattern since pin bb298af) for a screen reader and the tooltip. The assistant's name Dodi stays in knowledge and docs, never in the bar. Role `listen`: turquoise stripe (`--kcRoleStripeListen` in `standard-tokens.scss`) and the ear icon.

- **The frame brings:** grip with its hint (pointer drag, arrow keys in `KC_BAR_GRIP_STEP` = 10 px, Home and double click reset), fold button, conversation toggle, send and stop, the microphone with the level meter, the "Not corrected" marker, Esc scoped to the bar, and the hold-to-talk of the space bar (the field directive `kcBarField` with `[kcBarTalk]`, `kcBarRestore="always"`). Auditus keeps no copy: the guard `no-local-hold-to-talk.guard.spec.ts` fails when a directive that reads the space bar to talk, `appHoldToTalk` or a file called hold-to-talk comes back.
- **Auditus keeps:** the placement (clamping to `#main-content`, the place remembered per device, the lift above the explanation dialog, `bar-over-dialog`), the collapsed round robot icon, the bubbles (channel setup, greeting) in `kcBarAbove`, the transcript overlay in `kcBarTranscript`, the microphone hint in the row, and "insert original" and "stop the voice" in `kcBarFieldActions`. `ASSISTANT_BAR_ICONS` holds only robot, stopSpeaking and original.
- **Known differences and library gaps:** one list, `docs/klacks-divergences.md`, section "Library gaps of the shared bar (D2 to D5)"; the one spec that still pins a library gap (pointer capture) is titled "known gap of the shared bar". Shift+Enter does not send, but the field is a single-line `input`, so it makes no new line (the field was not turned into a textarea).
- **Phone:** on a handheld device (the library's `isHandheldDevice`) the microphone icon records itself and the bar offers no talk-mode switch (spec "on a phone the icon records itself").
- **Check by hand (cannot be proven by the specs):** arrow keys and Home on the grip, folding, hold-to-talk with a real microphone, the phone layout, the lift above the dialog, a screen reader.

## Third-party code and origin of copied files

Checked on 2026-11-27 against the installed packages in `node_modules` and the files of `Klacks.Ui` (same author, AGPL-3.0-only). Paths below `src/` here and below `C:\SourceCode\Klacks.Ui\src\` there are the same unless a different source path is named. "Unchanged lines" is the share of non-blank lines of our file that also occur in the source file.

### Copied from Klacks.Ui and trimmed

| File here (below `src/`) | Source (below `Klacks.Ui/src/`) | What was changed |
|---|---|---|
| `assets/standard-styles/modal-buttons.scss`, `pagination.scss`, `required-field.scss`, `standard-bootstrap-accents.scss`, `standard-button.scss`, `standard-controls.scss`, `standard-modal.scss`, `standard-tabs.scss` | same paths | Auditus' own since 2026-12-13, derived from Klacks.Ui: values replaced by the tokens of `standard-tokens.scss` and `typography.scss` (style-token package P2, see `../docs/style-tokens.md`), no longer byte-identical; `standard-modal.scss` is since package P3 a global partial (dialog header, body and footer only, loaded once by `src/styles.scss`) and no longer pulls in `modal-buttons.scss` |
| `assets/standard-styles/standard-search-input.scss` | same path | Auditus' own since 2026-12-13, derived from Klacks.Ui: values replaced by the tokens of `standard-tokens.scss` and `typography.scss` (style-token package P2, see `../docs/style-tokens.md`), no longer byte-identical; included once in `src/styles.scss` instead of by the component |
| `assets/standard-styles/colors.scss` | same path | the six `$voiceState…` variables removed |
| `assets/standard-styles/color-themes.scss`, `typography.scss` | same paths | Auditus' own since 2026-12-13, derived from Klacks.Ui: `color-themes.scss` has all eight themes (light, dark, high-contrast, blue, warm, oled, dimmed, klacks) plus six constant colour tokens in the base `:root` that replaced literals; `typography.scss` has an English header, the 40px key figure size, the 32px display size, the 24px key figure icon size, the 24px code input size and two letter spacings |
| `assets/standard-styles/standard-home-page.scss`, `standard-card-interior.scss`, `standard-dashboard.scss` | same paths | Auditus' own since 2026-12-13, derived from Klacks.Ui: values replaced by the tokens of `standard-tokens.scss` and `typography.scss` (style-token package P2, see `../docs/style-tokens.md`), no longer byte-identical; `standard-home-page.scss` also lost the rules no Auditus template uses (address nav, info and invoice containers) and with them the `nav-collapse.scss` partial, and in package P4 the dead headline `text-decoration` (with the colour token `--colorWorkplaceHeadlineDecoration`); `standard-dashboard.scss` has no user yet (the sister product's profile page does not load it either); `standard-card-interior.scss` is since package P3 a global partial with the card header and divider line only, loaded once by `src/styles.scss` |
| `styles.scss` (rule `.bottom-border-space`) | `styles.scss` lines 100-102 | none |
| `app/presentation/auth/_auth-card.scss` | same path | the background image replaced by `var(--backgroundColorWindow)` (95% unchanged lines); values replaced by tokens on 2026-12-13 |
| `app/presentation/shared/password-input/` (`.ts`, `.html`, `.scss`) | same folder | `.scss` values replaced by tokens on 2026-12-13; translated aria-labels, `signal` for the shown state, `name` and `maxLength` inputs, later the toggle labels as inputs (44% and 68% unchanged lines at the copy) |
| `app/presentation/shared/simple-pagination/` (`.ts`, `.html`, `.scss`) | same folder | `.scss` values replaced by tokens on 2026-12-13; `page` is a `model()` signal, default label key, later the translated labels of the direction links (54% and 78% unchanged lines at the copy) |
| `app/presentation/shared/search-input/` (`.ts`, `.html`, `.spec.ts`; `.scss` without the `@use` of the style partial) | same folder | `klacksyTarget` input and both `data-klacksy-target` attributes removed; translated `aria-label` of the input (new input `ariaLabelKey`) and of the button (`search.submit`); `maxLength` input; the debounce waits through the `WAIT` token instead of `timer()`, so the spec needs no fake timers; `standalone: true` and `CommonModule` removed (82%, 90% and 66% unchanged lines) |
| `app/presentation/toast/toast.service.ts`, `toast.interface.ts` | same files | interface trimmed to text, class name and delay and renamed from `IToast` to `Toast`; service logic kept (68% and 86% unchanged lines at the copy) |
| `app/color-themes-global-only.guard.spec.ts`, `copyright-header.guard.spec.ts`, `one-class-interface-per-file.guard.spec.ts`, `source-file-size.guard.spec.ts`, `toast-translated-text.guard.spec.ts` | `app/` with the same names | adapted to the folders and rules of this app (65% to 91% unchanged lines) |
| `app/testing/source-files.testing.ts`, `one-class-interface-per-file.testing.ts`, `source-file-size.testing.ts` | `app/source-files.testing.ts`, `app/one-class-interface-per-file.testing.ts`, `app/source-file-size.testing.ts` | the first with all lines unchanged, the other two with small adaptations (95% and 90% unchanged lines) |

### Modelled on Klacks.Ui, largely rewritten

These files started from a Klacks.Ui file but share less than 60% of their lines with it; they are listed because their structure comes from there.

| File here (below `src/`) | Model (below `Klacks.Ui/src/`) | Unchanged lines |
|---|---|---|
| `app/presentation/auth/login/` and `app/presentation/auth/setup/` (`.ts`, `.html`, `.scss`, `.spec.ts`) | the files of the same names | 19% to 50% |
| `app/layer-dependencies.guard.spec.ts`, `app/testing/layer-dependencies.testing.ts` | `app/layer-dependencies.guard.spec.ts`, `app/layer-dependencies.testing.ts` | 33% and 29% |
| `app/cookie-only-session.guard.spec.ts`, `app/write-retry.guard.spec.ts` | the files of the same names | 47% and 54% |
| `app/presentation/shared/confirm-dialog/` | `app/presentation/modal/deletewindow/` | new component, only the idea of the dialog follows the model |
| `app/presentation/workplace/profile/profile-home/`, `profile-custom-setting/` (`.html`, `.scss`; the card is the library's `<kc-appearance-card>` since 2026-12-18, same markup and styles) | `app/presentation/workplace/profile/profile-home/`, `profile-custom-setting/` | 50% to 97%; two tile rows (the second under the heading "Anmeldung und Sicherheit") instead of one, `h1`/`h2` with `margin: 0`, no `standard-controls` (global here) and no `toggle-switch` (not in Auditus) |
| `app/presentation/workplace/profile/profile-password/` | the custom-setting card | new tile in the same frame |
| `app/presentation/workplace/speech/speech-microphone-test-card.*` (deleted 2026-12-20, the card is the library's now) | `app/presentation/workplace/profile/profile-microphone-test/` | only the idea (device picker, four check lines, record and play); no code copied: no Whisper and no browser speech engine, a service with the page logic, the WAV encoder and the audio access in separate files, icon commands, the result from Auditus' own route |
| `app/presentation/workplace/profile/profile-picture/`, `profile-picture-crop-dialog/` | `app/presentation/workplace/profile/profile-picture/` (plain upload, round 200 px picture) | new tile in the same frame; the sister tile only uploads, this one checks the file by its first bytes, size and pixel size, then opens a crop dialog (round mask, move, zoom, keys) and sends a 256x256 JPEG made in the browser (re-encoding drops metadata); the picture is shown from `/api/profile/picture`, nothing is stored in the browser |
| `app/infrastructure/i18n/auditus-translate-loader.ts`, `src/build-info.ts` | `app/infrastructure/i18n/klacks-translate-loader.ts`, `build-info.ts` | 34% and 55%; no plugin texts, plain `BuildInfo` interface (no injection token) |
| `app/domain/constants/theme-options.constants.ts` (replaced on 2026-12-18 by the library's `@cogiart/common/theme`) | `AVAILABLE_THEMES` in `app/presentation/services/theme.service.ts` | order kept, labels as i18n keys instead of English text |
| `app/presentation/icons/icon-user`, `icon-address-book`, `icon-setting`, `icon-refresh`, `icon-sign-out` (`.component.ts`) | `app/presentation/icons/icon-user`, `address-book`, `icon-setting`, `icon-refresh-schedule`, `icon-sign-out` | the SVG shapes and their opacities unchanged; ids and invisible bounding boxes dropped; every shape painted in `currentColor`; a `selected` input instead of the imperative `ChangeColor()` (owner decision 2026-11-27: the route decides the selected icon, not the last click) |
| `app/presentation/icons/icon-notes.component.ts`, `icon-tray.component.ts` | none (the owner's drawing, given 2026-11-27) | painted like the nav icons |
| `app/presentation/icons/account-icon/` (the twelve account icons) | none | `mail-*` and `chat-*`: SVGs the owner gave 2026-11-27 (the same icon family as the sister product's icons); `network-*`: drawn for Auditus in that style (generic symbols, no brand logos); every shape in `currentColor` at full or 30 % opacity |
| `assets/images/login-background.jpg` with `app/presentation/auth/_auth-card.scss` | `assets/png/login-background.png` and the background of `app/presentation/auth/_auth-card.scss` | the owner's darkened JPEG of the sister product's sign-in photo (a person at a laptop), chosen by the owner 2026-11-27; **source and licence of the photo not recorded: clarify (stock licence that allows redistribution, model release) before this repository goes public, otherwise replace it** |
| `app/presentation/icons/icon-logo.component.ts` | `app/presentation/icons/icon-logo.component.ts` | only the colouring (ring in `--iconSelectedColor` at 0.6, mark in `--iconStandartColor` at 0.4); the drawing is the owner's Auditus logo (draft of 2026-11-27) |

The nav icons are the owner's icons of the sister product (owner, 2026-11-27: bought long ago, his, mostly modified by him). Nothing else was copied: no images, photos, logos or flags (the remaining small icons in buttons come from `@fortawesome/free-solid-svg-icons`), no fonts of Klacks (the font is `@fontsource/roboto`), no Klacks text. `src/assets/` holds the SCSS files named above and the four language files in `assets/i18n/` (de, en, fr, it; fr and it machine-translated and checked, shared terms taken from the sister product's fr/it files). A new text needs all four files; the catalogue guard checks this.

### Packages that end up in the delivered files

Licences as declared in each package's own `package.json` (`license`) and checked against the `LICENSE` file shipped in the package. The page `/licence/third-party` "Lizenzen der verwendeten Bausteine" (linked from the footer and the licence page) is a document like the privacy page of Klacks: one numbered section with a table (component, version, licence) per part, then every distinct licence text once with the components it applies to. The parts are web interface (npm), server (the .NET runtime, MIT on Linux and macOS and the .NET Library License on Windows, and the NuGet runtime packages of a release publish) and helper programs (Go modules for Windows, Linux and macOS; for the Signal helper also its Rust crates, the Rust standard library and the statically linked Windows runtimes). The page reads `src/assets/licences/third-party-licences.json`; the same texts as plain files (`web.txt`, `server.txt`, `helpers.txt`) sit next to it in the repository, for the notices next to the helper programs; they are not part of the web build. Both are written by `node scripts/generate-third-party-licences.mjs` (repository root); run it by hand after every dependency change. The guard `ThirdPartyLicencesGuardTests` fails when a direct NuGet or npm dependency is missing from the catalogue. Build and test tools (`@angular/build`, `@angular/cli`, `vitest`, `jsdom`, `eslint` and others) are not part of the delivered files and are not listed.

| Package (installed version) | Licence | Licence file in the package |
|---|---|---|
| `@angular/common`, `compiler`, `core`, `forms`, `localize`, `platform-browser`, `router` (22.3.0) | MIT | yes |
| `@ng-bootstrap/ng-bootstrap` (21.0.0) | MIT | yes |
| `bootstrap` (5.3.9; only its SCSS is compiled into our stylesheet, no JavaScript) | MIT | yes |
| `@popperjs/core` (2.11.8) | MIT | yes (`LICENSE.md`) |
| `@ngx-translate/core` (15.0.0) | `package.json` says "SEE LICENSE IN LICENSE", but the installed package ships **no** licence file; the generator takes the upstream MIT text from `scripts/third-party-licences/upstream/`. The upstream repository https://github.com/ngx-translate/core has an MIT licence file (copyright 2018 Olivier Combe, 2024 Andreas Löw / CodeAndWeb GmbH), read on 2026-11-27. | no |
| `@fortawesome/angular-fontawesome` (5.1.0) | MIT | yes |
| `@fortawesome/fontawesome-svg-core` (7.3.1) | MIT | yes (`LICENSE.txt`) |
| `@fortawesome/free-solid-svg-icons` (6.7.2) | CC-BY-4.0 for the icons and MIT for the code. Attribution: "Font Awesome Free by Fonticons, Inc. - https://fontawesome.com" | yes (`LICENSE.txt`) |
| `@fontsource/roboto` (5.3.0) | SIL Open Font License 1.1 (the font files); the package declares only OFL-1.1 | yes |
| `rxjs` (7.8.2) | Apache-2.0 | yes (`LICENSE.txt`) |
| `zone.js` (0.15.1) | MIT | yes |
| `tslib` (2.9.1) | 0BSD | yes (`LICENSE.txt`) |

`package-lock.json` pins the versions; a later `npm ci` installs exactly these.
