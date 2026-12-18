# Style tokens: one consistent look

Owner decision of 2026-12-13. This file holds the rule, the token scale and the record of the migration, which ended with
package P4 on 2026-12-13 (no file is exempt any more beyond the named exceptions below); the guard
`Klacks.Distill.Ui/src/app/style-tokens-only.guard.spec.ts` enforces the rule. The final token list is at the end.

## Rule

- **Layout may stay local** in a component stylesheet: grid, flex, `width`/`height` and their min/max, `position`, `inset`,
  `top`/`left`, `z-index`, `overflow`, media and container query breakpoints.
- **Values come only from global tokens** (CSS custom properties): `margin*`, `padding*`, `scroll-margin*`, `scroll-padding*`,
  `gap`/`row-gap`/`column-gap`, `border-spacing`, `border-radius*`, the width part of `border*`,
  `outline`/`outline-width`/`outline-offset`, `box-shadow`, `text-shadow`, `font-family` (`--fontFamilyBase`, `--fontFamilyMono`),
  `font-size`, `letter-spacing`, `stroke-width`, `background-image` (no literal `url()` or gradient) and the colours (`color`,
  `background`, `background-color`, `border*-color`, `outline-color`, `fill`, `stroke`).
- **A look repeated in several components becomes a global class** in `Klacks.Distill.Ui/src/assets/standard-styles/`, loaded
  once by `src/styles.scss` (a global class has no attribute selector, so a component rule still wins where it must).
- **No formatting in HTML or TypeScript:** no `style=` attribute, no `[ngStyle]`/`[style]`, no `[style.*]` binding except the
  permitted runtime bindings below, no inline `styles:` in `@Component`, no host style binding.

Allowed values in a guarded property: `0` (with or without unit), `auto`, `none`, `inherit`, `initial`, `unset`, `currentColor`,
`transparent`, border styles (`solid`, `dashed`, ...), percentages, unitless numbers, `var(--token)` and `calc()`/`min()`/
`max()`/`clamp()`/`color-mix()` built only from those. Not allowed: any non-zero number with a unit (`px`, `rem`, `em`, `vh`, `ch`, ...), hex colours,
`rgb()`/`hsl()`, colour names, Sass variables or functions (`$x`, `colors.$x`, `#{...}`, `rgba($x, ...)`), and a literal hidden in
a `var()` fallback (`var(--x, #ced4da)` counts as a literal). A local custom property outside the token files may
not hold a literal length or colour either (`--pad: 13px` counts).

**Every `var(--name)` in a stylesheet must name a defined custom property** (since 2026-12-13; a misspelt or missing name makes
the browser fall back or drop the declaration silently, a fallback does not excuse it). Defined are: the properties of the token
files (`standard-tokens.scss`, `typography.scss`, `color-themes.scss`); the Bootstrap variables the app sets itself in
`src/styles.scss` (`--bs-body-color`, `--bs-body-bg`, `--bs-emphasis-color`, `--bs-secondary-color`, `--bs-border-color`) and in
`standard-bootstrap-accents.scss`; a custom property defined in the same stylesheet; and the named list
`FOREIGN_CUSTOM_PROPERTIES` in `src/app/testing/style-tokens.testing.ts` (properties written at runtime by TypeScript or inherited
from an ancestor component, each with the file that defines it and its reason). Any other `--bs-*` (for example `--bs-danger`,
`--bs-tertiary-bg`) is Bootstrap's own constant and does not follow the Distill theme, so it is not allowed. A name built by Sass
interpolation (`var(#{$name})`, `var(--#{$name})`, `var(--x-#{$name})`) cannot be checked and counts as a finding. A property
counts as defined when any theme or rule of those files defines it (the guard does not check that a theme or a selector scope
covers every use).

**`calc()` of tokens is an exception, not a second scale** (owner decision of 2026-12-13, permanent): spacing uses the steps; a
`calc()` is written only for a rare odd size that no step meets within 2px (a layout offset such as 140px, the page padding
plus the assistant bar height, a padding that compensates a thicker border). Every such case is listed in the calc table below. A
size that comes back in several places gets its own token instead (owner decision of 2026-12-13 for 48px and 80px, P4).

`stroke-width` written as an SVG presentation attribute (`stroke-width="2"` in an icon template) is icon geometry in viewBox
units and is not scanned; a unitless `stroke-width` in a stylesheet is allowed as well.

### Token files (excluded from the guard)

| File | Holds |
|---|---|
| `src/assets/standard-styles/standard-tokens.scss` | spacing, radius, border width, focus ring and halo, shadow |
| `src/assets/standard-styles/typography.scss` | font families `--fontFamily*`, font sizes `--fontSize*`, letter spacings `--letterSpacing*`, `--controlHeight` |
| `src/assets/standard-styles/color-themes.scss` | colours per theme; constant colours in the base `:root` only |
| `src/assets/standard-styles/colors.scss` | Sass colour variables that feed `color-themes.scss` |

All `:root` token files are global-only partials (`color-themes-global-only.guard.spec.ts`), loaded once by `src/styles.scss`.
Since 2026-12-13 every file in `standard-styles` is Distill's own (derived from Klacks.Ui, no longer byte-identical).

### Named exceptions (permanent)

| File | What | Why |
|---|---|---|
| `presentation/shared/qr-code/qr-code.component.scss` | `fill: #ffffff`, `fill: #000000` | a QR code must be black on white in every theme |
| `src/styles.scss` | `margin: -1px` in `.sr-only` | visually-hidden pattern, not a look |
| `presentation/auth/_auth-card.scss` | `background-image: url("../../../assets/images/login-background.jpg")` | the one background photo of the sign-in pages is an asset, not a value of the scale; the url() is relative to the partial, which the Sass importer rebases per component stylesheet |
| `workplace/dashboard/dashboard.component.html` | `[style.flex-grow]` | share of a progress bar part is data |
| `workplace/profile/profile-picture-crop-dialog/...component.html` | `[style.width.px]`, `[style.height.px]` | crop viewport sized at runtime |

### Global classes

| Class | File | Look | Used by |
|---|---|---|---|
| `.surface-panel` | `standard-styles/standard-surface.scss` | thin card border, `--radiusLg`, card background | assistant action card, assistant transcript, briefing banner, briefing panel |
| `.floating-bubble` | `standard-styles/standard-surface.scss` | thin card border, `--radius2xl`, card background, `--shadowRaised` | assistant greeting bubble, channel setup bubble |
| `.modal-header` (with `.modal-title`), `.modal-body`, `.modal-footer` | `standard-styles/standard-modal.scss` | dialog frame: header and footer padding and divider lines, title size, footer wrap and gap (P3) | every dialog (31 templates) |
| `.container-header`, `.container-line` | `standard-styles/standard-card-interior.scss` | card header (padding, `--fontSizeCardHeader`, 50px height) and divider line (P3) | the workplace cards (24 templates) |
| `input.code-input` | `standard-styles/standard-code.scss` | monospace, `--fontSizeCodeInput`, `--letterSpacingCode` (P3) | the shared code input (sign-in, setup, cancel changes, step-up, second factor dialogs) and the Telegram login code |
| `.user-code` | `standard-styles/standard-code.scss` | a code shown to be typed elsewhere: thin frame, `--radiusMd`, bold, `--fontSizeDisplay`, `--letterSpacingCode`, selected with one click (P3) | device code dialog, Discourse dialog, linked-device dialog |
| icon commands | `standard-styles/standard-icon-command.scss` | round icon buttons (P1) | all icon commands |
| `.chip` | `standard-styles/standard-chip.scss` | small bordered label | notes labels, message state |
| `.list-editor`, `.list-editor-commands` | `standard-styles/standard-list-editor.scss` | inline editor row of a settings list | sender block, private destinations, speech glossary |
| `.field-error` (with `.error-text` inside), `.load-state` | `standard-styles/standard-field-feedback.scss` | error region of a field or form: one line kept free, `--colorInvalid`, 4px above, 4px under each message; loading line of a card in `--colorInactive` | 41 dialogs, cards and pages with a field error, 8 cards with a loading line |

The five nav icons (user, notes, tray, setting, refresh) share the component stylesheet `presentation/icons/nav-icon.scss`
(`--iconStandartColor`, and `--iconSelectedColor` while the host carries `.nav-icon-selected`); the former `[style.color]`
binding and `NavIconColorService`, which read the two custom properties through JavaScript, are gone.

## Token scale

Chosen from a histogram of the literal values on `origin/main` (2026-12-13, 0/auto/none/%/inherit excluded, counted per literal).
Names follow the existing camelCase custom properties (`--fontSizeLabel`, `--controlHeight`) and the common t-shirt ladder
(`2xs`, `Xs`, `Sm`, `Md`, `Lg`, `Xl`, `2xl` ... as in Tailwind). The suffix is relative within its family only: `--spaceLg` is
12px, `--radiusLg` 8px. Klacks.Ui has no spacing or radius tokens, so there was nothing to align with.

### Spacing (margin, padding, gap)

Histogram: 8px 203, 4px 149, 12px 143, 16px 80, 20px 41 (+12x 1.25rem), 30px 40, 6px 36, 2px 25, 10px 20, 24px 17, 32px 10,
40px 10, 14px 7, 15px 6, 25px 5, others below 5.

| Token | Value |
|---|---|
| `--space2xs` | 2px |
| `--spaceXs` | 4px |
| `--spaceSm` | 6px |
| `--spaceMd` | 8px |
| `--spaceLg` | 12px |
| `--spaceXl` | 16px |
| `--space2xl` | 20px |
| `--space3xl` | 24px |
| `--space4xl` | 32px |
| `--space5xl` | 40px |
| `--space6xl` | 48px (new in P4): replaced the five `calc(var(--space5xl) + var(--spaceMd))` of `_auth-card` (twice), `settings-section-header`, `profile-home` and `profile-picture` |
| `--cardInset` | 30px: inline inset of card content, from the Klacks.Ui card interior (40 uses, not snapped to 32) |
| `--pageInsetWide` | 80px (new in P4): inline offset of the page headline, the first card and the profile rows on wide screens (>= 1370px); replaced the `calc(2 * var(--space5xl))` of `standard-home-page.scss` and `profile-home` |

Negative spacing is written `calc(-1 * var(--spaceXl))`.

### Corner radius

Histogram: 5px 28, 4px 24, 6px 8, 8px 6, 2px 6, 12px 4, 16px 2, 10px 2, 24px/9px/0.25rem 1; 50% (circles) is allowed as is.
The single 24px (assistant input row) is written `calc(2 * var(--radiusXl))`.

| Token | Value |
|---|---|
| `--radiusXs` | 2px |
| `--radiusMd` | 6px (Bootstrap's `--bs-border-radius`); since the owner decision of 2026-12-13 also the old 4px and 5px |
| `--radiusLg` | 8px |
| `--radiusXl` | 12px |
| `--radius2xl` | 16px: chat and floating bubbles (greeting, channel setup, transcript lines); 12px would have been a 4px snap |
| `--radiusPill` | 999px: a fully rounded end whatever the height (notification badge) |

`--radiusSm` (4px) and `--radiusCard` (5px) were merged into `--radiusMd` on 2026-12-13 (owner decision); every former use is a
1-2px change and listed in the snap list.

### Border width, focus ring, focus halo

Histogram: 1px 73 declarations, 2px 49 (mostly focus outlines `2px solid var(--colorFocus)`), 3px 3, 4px 3.

| Token | Value |
|---|---|
| `--borderWidthThin` | 1px |
| `--borderWidthThick` | 2px |
| `--borderWidthAccent` | 3px (new in P4): the coloured bar at the start of a quoted or highlighted block (verbatim gist of a note, domain warning of the hide-sender dialog) |
| `--borderWidthHeavy` | 4px (new in P3): emphasised frame, the round profile picture frame and the drop target while a picture is dragged over it |
| `--focusRingWidth` | 2px (outline width of the focus ring) |
| `--focusRingWidthStrong` | 3px (new in P4): the clearer ring around a focused, landed or keyboard-active note card |
| `--focusRingOffset` | 2px (outline offset of the focus ring) |
| `--focusHaloWidth` | 4px: spread of the soft focus shadow around a control or button (Bootstrap's 0.25rem) |

4px borders became `--borderWidthHeavy` in P3 (two uses, both in `profile-picture`); the two 3px accent bars of P4 got
`--borderWidthAccent` instead of a snap. The one 3px focus outline (note card) is a focus ring, not a bar: it got
`--focusRingWidthStrong` (lossless; a spec asks for this clear ring on purpose).

### Shadow

Histogram: `0 2px 10px rgb(0 0 0 / 14%)` 4, single uses of `0 4px 8px 15%`, `0 4px 12px 15%`, `0 4px 16px 18%`,
`0 6px 16px 40%`. Rings (`0 0 0 2px var(--x)`) need no shadow token: they become `0 0 0 var(--borderWidthThick) var(--x)`.

| Token | Value |
|---|---|
| `--shadowRaised` | `0 2px 10px rgb(0 0 0 / 14%)` |
| `--shadowFloating` | `0 4px 12px rgb(0 0 0 / 15%)` |
| `--shadowOverlay` | `0 6px 16px rgb(0 0 0 / 40%)` |
| `--shadowScrim` | `0 0 0 9999px rgb(0 0 0 / 50%)` (new in P3): darkens everything around a cut-out, the round mask of the profile picture crop dialog (was `rgba(0, 0, 0, 0.5)`, same colour) |

### Font size (`typography.scss`)

`--fontSizeKeyFigure` 40px (new in P4: the large number of a dashboard key figure tile, lossless), `--fontSizeDisplay` 32px (new in P2: one-time codes to read off the screen and type elsewhere; the device code dialog now, the
Discourse and linked-device dialogs in P3), `--fontSizeCodeInput` 24px (new in P3, owner decision of 2026-12-13: one size for every
input that takes a one-time code, see the global class `input.code-input`), `--fontSizeKeyFigureIcon` 24px (new in P4: the icon in
the round badge of a key figure tile, was 1.6rem = 25.6px; its own name, so the dashboard does not depend on the code input size),
`--fontSizeHeadline` 23px, `--fontSizeTitle` 18px, `--fontSizeCardHeader` 16px,
`--fontSizeBase` 14px, `--fontSizeLabel` 13px, `--fontSizeSmall` 12px, `--fontSizeXSmall` 11px, `--fontSizeTiny` 10px,
`--fontSizeMicro` 9px. `rem` is lossless only at the 16px browser root; `em` depends on the parent and is never lossless: every
`em` font size is a snap, worked out at the inherited size (14px body unless noted).

### Letter spacing (`typography.scss`, new in P2)

Values found: 0.15em 5 (codes), 0.5px 2 (upper-case section headers), 0.1em 1 (code input).

| Token | Value |
|---|---|
| `--letterSpacingCaps` | 0.5px: upper-case section headers |
| `--letterSpacingCode` | 0.15em: one-time codes, shown and typed (the code input moved from 0.1em, see snap list) |

### Colour tokens added in P2 (base `:root` of `color-themes.scss`, the same in every theme)

| Token | Value | Replaced |
|---|---|---|
| `--dangerActionColor` | `#ff3333` | `colors.$standartRedLiteColor` (danger buttons) |
| `--colorInvalid` | `#dc3545` | the literal invalid-field red of `required-field.scss` |
| `--paginationFocusColor` | `dimgrey` | the focus ring colour of the pagination |
| `--standartHoverBackground` | `#e9ecef` | the fallback of `var(--standartHoverBackground, #e9ecef)`, which was defined nowhere |
| `--standartActiveBackground` | `#0d6efd` | the fallback of `var(--standartActiveBackground, #0d6efd)`; the klacks theme keeps its own `#0e6e6b` |
| `--standartActiveColor` | `#fff` | the fallback of `var(--standartActiveColor, #fff)`, defined nowhere |

`colors.$standartWhiteColor` and `white` as text on a coloured button became `--onAccent` (`#ffffff` in all eight themes).

## Mapping (old literal to token)

Lossless (exactly on a step, zero visual change):

| Old | Token |
|---|---|
| 2px | `--space2xs` / `--radiusXs` |
| 4px, 0.25rem | `--spaceXs` |
| 6px | `--spaceSm` / `--radiusMd` |
| 8px, 0.5rem | `--spaceMd` / `--radiusLg` |
| 12px, 0.75rem | `--spaceLg` / `--radiusXl` |
| 16px, 1rem | `--spaceXl` / `--radius2xl` |
| 20px, 1.25rem | `--space2xl` |
| 24px, 1.5rem | `--space3xl` |
| 30px (spacing) | `--cardInset` |
| 32px, 2rem | `--space4xl` / `--fontSizeDisplay` |
| 40px | `--space5xl` |
| 48px | `--space6xl` |
| 80px page offset on wide screens | `--pageInsetWide` |
| 40px font size | `--fontSizeKeyFigure` |
| 1px border | `--borderWidthThin` |
| 2px border | `--borderWidthThick` |
| 3px accent bar | `--borderWidthAccent` |
| 4px border | `--borderWidthHeavy` |
| 2px outline / outline-offset | `--focusRingWidth` / `--focusRingOffset` |
| 3px focus outline (note card) | `--focusRingWidthStrong` |
| 0.25rem focus shadow spread | `--focusHaloWidth` |
| 23/18/16/14/13/12/11/10/9px font size | `--fontSizeHeadline` ... `--fontSizeMicro` |
| radius that equals half the height | `--radiusPill` |

Snaps (max ±2px), every one listed in the snap list below. **Ties round up** (as P1 did with `10px 14px` to `12px 16px`):
10px to 12, 14px to 16, 15px to 16, 25px to 24, 3px to 4, 5px to 6, 18px to 20, 22px to 24, 1px spacing to 2;
radius 4px and 5px to 6 (owner decision); `em` font sizes to the nearest step at the inherited size.

**Values more than 2px away from every step** are written as a `calc()` of tokens, which is lossless and guard-legal, or snapped
by at most 2px when that lands on a step. 48px and 80px, which came back several times, got their own tokens in P4 (owner
decision). The calc cases that remain:

| File | Property | Value | Written as |
|---|---|---|---|
| `legal/third-party-licences` | `h2` margin-top | 28px | `calc(var(--space3xl) + var(--spaceXs))` |
| `standard-styles/standard-home-page.scss` (>= 1370px) | `.container-headline` padding-top | 70px | `calc(var(--space5xl) + var(--cardInset))` |
| `surface/shell` | `.shell-main` padding-bottom | 84px (page padding plus assistant bar height) | `calc(var(--spaceXl) + var(--controlHeight) + 2 * (var(--spaceSm) + var(--borderWidthThin) + var(--spaceMd)))` |
| `surface/assistant-bar` | `.bar-row` border-radius | 24px | `calc(2 * var(--radiusXl))` |
| `standard-styles/guide-highlight.scss` | halo spread / outline-offset | 6px / 4px | `calc(var(--focusHaloWidth) + var(--focusRingWidth))` / `calc(2 * var(--focusRingOffset))` |
| `workplace/profile/profile-home` (P3) | `.container-profile-login-margin` margin-inline-end | 140px | `calc(3 * var(--space5xl) + var(--space2xl))` |
| `workplace/mailboxes/account-appearance-dialog` (P3) | `.icon-option.selected` padding | 7px 3px: the base padding 8px 4px minus the extra 1px of the thicker selected border, so the option does not grow when selected | `calc(var(--spaceMd) + var(--borderWidthThin) - var(--borderWidthThick))` and the same with `--spaceXs` |
| `workplace/speech/speech-microphone-test-card` (P4) | `.check-text` padding-inline-start | 28px: the text under a check lines up with its name after the icon | `calc(var(--space3xl) + var(--spaceXs))` |

The overlay gap of the assistant bar is the local custom property `--assistantOverlayGap` on its host (used by the
transcript inside it, with `--spaceMd` as fallback). The shell calc mirrors the assistant bar: block padding `--spaceMd`, row padding `--spaceSm`, row border `--borderWidthThin`,
input height `--controlHeight`. Changing one of them in `assistant-bar.component.scss` means changing the shell sum too (the Sass
variables that used to compute it are gone, because the guard does not allow Sass values in guarded properties).

## Snap list (visible changes)

Paths below `presentation/` or `standard-styles/`. "Users" counts the compiled stylesheets that contain the rule (the partial
itself included; a partial `@use`d by several components appears once per component).

### P1

| File | Property | Old | New |
|---|---|---|---|
| `surface/security-banners/security-banner.scss` | `.security-banner` padding | `10px 14px` | `var(--spaceLg) var(--spaceXl)` = 12px 16px (+2px each) |
| `surface/security-banners/security-banner.scss` | `.security-banner-title` font-size | `1.05em` (14.7px at the inherited 14px) | `var(--fontSizeBase)` = 14px (-0.7px) |

### Radius merge (owner decision 2026-12-13): 4px and 5px become 6px

| File | Rule | Old | New |
|---|---|---|---|
| `workplace/_page.scss` (P1 file, 12 users) | `.empty` (empty state), `.table-wrap` | 5px | 6px |
| `auth/_auth-card.scss` (8 users: login, setup, cancel, legal pages) | `.container` | 5px | 6px |
| `standard-styles/modal-buttons.scss` (39 users) | `.save-btn`, `.save-btn-ok`, `.new-btn`, `.delete-btn`, `.edit-btn`, `.normal-btn` | 4px | 6px |
| `standard-styles/standard-button.scss` (global) | all `.btn` variants | 4px | 6px |
| `standard-styles/standard-modal.scss` (32 users) | `.modal-body .form-group .form-control`, `.error-message` (never on screen: no template uses the class, see P3) | 4px | 6px |
| `standard-styles/standard-controls.scss` | `.btn-selector`, `.selector-dropdown-menu` | 4px | 6px |
| `standard-styles/standard-tabs.scss` (3 users) | `.nav-link` top corners | `4px 4px 0 0` | `6px 6px 0 0` |
| `standard-styles/required-field.scss` | `.validation-summary` | 0.25rem | 6px |
| `standard-styles/standard-home-page.scss` | `.container-profile`, `.container-setting-small` | 5px | 6px |
| `standard-styles/standard-dashboard.scss` (no user yet) | card, controls, select, button | 5px | 6px |
| `shared/chat-markdown` | `.md-code`, `.md-pre` | 4px | 6px |
| `shared/simple-pagination` | `.entry-info` | 4px | 6px |
| `surface/briefing/briefing-panel` | `.briefing-point` | 4px | 6px |
| `surface/header/header` | `.product-logo`, `.sign-out-button` | 4px | 6px |
| `surface/header/notification-bell` | `.bell-panel` | 5px | 6px |
| `surface/nav/nav` | `.nav-link-icon` | 4px | 6px |
| `surface/assistant-transcript` | bubble tail corner (`border-start-start-radius`, `border-start-end-radius`) | 4px | 6px |

### P2 spacing

| File | Rule and property | Old | New |
|---|---|---|---|
| `auth/_auth-card.scss` (8 users) | `.auth-title` margin-bottom | 15px | 16px |
| `auth/_auth-card.scss` (8 users) | `.first` padding-inline (wide screens) | 50px | 48px, `--space6xl` since P4 (-2) |
| `legal/third-party-licences` | `h2` margin-bottom / `h3` margin-top | 10px / 22px | 12px / 24px |
| `standard-styles/standard-modal.scss` (32 users) | `.modal-header`, `.modal-footer` padding-block | 15px | 16px |
| `standard-styles/standard-modal.scss` | `.error-message` padding (never on screen: no template uses the class, see P3) | `10px 14px` | `12px 16px` |
| `standard-styles/standard-modal.scss` | `.red-font`, `.blue-font`, `.darkgrey-font` margin-top (never on screen: no template uses the class, see P3) | 10px | 12px |
| `standard-styles/standard-modal.scss` | `.row-line-modal`, `-inline`, `-inline1` margin-top (never on screen: no template uses the class, see P3) | 5px | 6px |
| `standard-styles/standard-modal.scss` | `.gap-modal` padding-inline-end (never on screen: no template uses the class, see P3) | 10px | 12px |
| `standard-styles/standard-button.scss` | `.btn` variants padding-inline | 18px | 20px |
| `standard-styles/standard-controls.scss` | `.checkbox-label` padding-inline-end | 25px | 24px |
| `standard-styles/pagination.scss` | `.maxSize-selection` margin-inline-end / margin-top | 10px / 3px | 12px / 4px |
| `standard-styles/pagination.scss` | `.entry-row` padding-inline-end | 1px | 2px |
| `standard-styles/standard-card-interior.scss` (26 workplace cards) | `.container-header` padding-top, `.container-line` margin-top | 25px | 24px |
| `standard-styles/standard-card-interior.scss` (26 workplace cards) | `.first` padding-top (never on screen: no template uses the class, see P3) | 10px | 12px |
| `standard-styles/standard-dashboard.scss` (no user yet) | header padding-top, line margin-top / card header padding-bottom / button padding-inline | 25px / 15px / 14px | 24px / 16px / 16px |
| `standard-styles/standard-home-page.scss` (<= 1320px) | `.container-headline` padding-top | 14px | 16px |
| `shared/simple-pagination` | `.pagination` gap | 15px | 16px |
| `shared/note-open-button` | `.set-up-gear` padding | 1px | 2px |
| `shared/recovery-codes-list` | `.codes` padding-inline-start | 2em (29.4px) | 30px (`--cardInset`) |
| `surface/assistant-action-card` | `.action-notes` padding-left | 18px | 20px |
| `surface/channel-setup/setup-playbook-panel` | `.prepare` padding-inline-start | 18px | 20px |
| `surface/assistant-bar` | `.bar-row` padding-inline | 10px | 12px |
| `surface/assistant-greeting` | `.greeting` padding-inline-start / `.greeting-guide` column gap | 14px / 10px | 16px / 12px |
| `surface/channel-setup/channel-setup-bubble` | `.channel-bubble` padding | `10px 14px` | `12px 16px` |

### P2 font size and letter spacing

| File | Rule | Old | New |
|---|---|---|---|
| `auth/login`, `auth/setup` | `.code-hint`, `.choice-hint` | 0.875em (12.25px) | 12px |
| `auth/setup` | `.admin-hint` / `.manual-key` | 0.75em (10.5px) / 1.05em (14.7px) | 11px / 14px |
| `legal/third-party-licences` | `h2` / `h3` | 1.35rem (21.6px) / 1.1rem (17.6px) | 23px / 18px |
| `shared/chat-markdown` | `.md-code`, `.md-pre` | 0.9em (12.6px) | 13px |
| `shared/note-open-button` | `.set-up-gear` | 0.6em (8.4-9.6px) | 9px |
| `shared/recovery-codes-list` | `.codes` | 1.05em (14.7px) | 14px |
| `shared/ring-gauge` | `.ring-value` / off value / `.ring-label` | 1.25rem (20px) / 0.95rem (15.2px) / 0.7rem (11.2px) | 18px / 16px / 11px |
| `shared/status-dot` | `.status-dot` | 0.55rem (8.8px) | 9px |
| `surface/assistant-bar` | `.bar-bubble` icon | 1.25rem (20px) | 18px |
| `surface/briefing/briefing-panel` | `.briefing-panel-title` / `.briefing-group` | 1.15rem (18.4px) / 0.95rem (15.2px) | 18px / 16px |
| `standard-styles/standard-modal.scss` (32 users) | `.modal-header .close` (never on screen: no template uses the class, see P3) | 24px | 23px |
| `shared/code-input` | `.code-input` letter-spacing | 0.1em | 0.15em |

### P2 radius, rings and shadows

| File | Rule | Old | New |
|---|---|---|---|
| `surface/header/notification-bell` | `.bell-badge` border-radius | 9px | `--radiusPill` (unchanged on the 18px badge) |
| `standard-styles/modal-buttons.scss`, `standard-button.scss` | focus halo of buttons | 3px | 4px |
| `standard-styles/required-field.scss` | `.form-control.is-invalid` halo | 0.2rem (3.2px) | 4px |
| `standard-styles/pagination.scss` | focus ring of the active page link | 0.1rem (1.6px) | 2px |
| `standard-styles/standard-controls.scss` | `.selector-dropdown-menu` shadow | `0 4px 8px 15%` | `--shadowFloating` (`0 4px 12px 15%`) |
| `surface/assistant-transcript` | `.transcript` shadow | `0 4px 16px 18%` | `--shadowFloating` |

### P2 colours that now follow the theme (light theme unchanged)

| File | Rule | Old | New |
|---|---|---|---|
| `standard-styles/required-field.scss` | `.validation-summary` background, border, text | fixed `#f8d7da`, `#f5c6cb`, `#721c24` | `--alertDanger*`: differs in dark, high-contrast, oled and dimmed |
| `standard-styles/standard-modal.scss` (32 users) | `.error-message` background and text (never on screen: no template uses the class, see P3) | fixed `red` (10% background) | `--standartRedColor`: differs in dark, high-contrast, blue, warm, oled and dimmed |

### P3 code inputs (owner decision of 2026-12-13: one size for every code input)

| Where | Old | New |
|---|---|---|
| shared `code-input` (sign-in, first-start setup, cancel changes, step-up dialog, disable second factor, recovery codes dialog, authenticator enrolment) | 14px (`input.form-control` of `standard-controls.scss`) | 24px `--fontSizeCodeInput` (+10px), still in the 38px control height |
| `mailboxes/telegram-sign-in-dialog` login code | 1.5rem (24px) in the default font | 24px, now monospace like the shared code input |

Both now come from the global class `input.code-input` (`standard-code.scss`); the component rule of the shared code input
and the font size and letter spacing of the Telegram rule were removed. Displayed codes keep `--fontSizeDisplay`: their three
identical `.user-code` rules became one global class; the linked-device code is now selected with one click like the other two
(`user-select: all`); it keeps its local `display: inline-block`.

### P3 spacing, radius and font size

| File | Rule and property | Old | New |
|---|---|---|---|
| `workplace/ai-settings/models-card/model-sync-result-dialog` | `.switched-off` padding-left | 1.2em (16.8px) | 16px |
| `workplace/ai-settings/providers-card/provider-discover-dialog` | `.warning` border-radius | 5px | 6px |
| `workplace/ai-settings/sync-log-card` | `.detail` padding-left | 26px | 24px |
| `workplace/mailboxes/account-appearance-dialog` | `.icon-option` border-radius | 5px | 6px |
| `workplace/mailboxes/accounts-card` | `.account-row` padding-block | 10px | 12px |
| `workplace/mailboxes/mail-provider-hint` | `.provider-hint` border-radius | 5px | 6px |
| `workplace/mailboxes/mailbox-add-dialog` | `.server-summary` border-radius | 5px | 6px |
| `workplace/mailboxes/misskey-add-dialog` | `.done-user` font-size | 1.15em (16.1px) | 16px |
| `workplace/mcp/mcp-key-dialog` | `.warning` border-radius | 5px | 6px |
| `workplace/profile/profile-custom-setting` (since 2026-12-18 the library's `appearance-card`, same SCSS) | `.lang-select` margin-inline-start | 10px | 12px |
| `workplace/profile/profile-home` | `.container-profile`, `.container-profile-small` border-radius | 5px | 6px |
| `workplace/profile/profile-picture` | `.fileupload` padding-inline | 50px | 48px (`--space6xl` since P4) |
| `workplace/profile/profile-picture-crop-dialog` | `.viewport` border-radius | 4px | 6px |
| `workplace/profile/totp-enrolment-dialog` | `.manual-key` font-size | 1.05em (14.7px) | 14px |

The snap list of P3 was produced mechanically: every stylesheet compiled before and after, tokens resolved to px, and every
declaration whose value changed listed. All other P3 replacements are exactly on a step.

### P3 and P4: the dead headline decoration (owner decisions 6 and P4-4)

`standard-home-page.scss` and `profile-home` wrote `var(-colorWorkplaceHeadlineDecoration)` (one dash), which made the whole
`text-decoration` declaration invalid. P3 corrected the dash, but the declaration was `text-decoration: none solid ...`: the line
was `none`, so the colour was never painted, and the element is an `h1` without a decoration of its own. P4 deleted the four
declarations and the colour token `--colorWorkplaceHeadlineDecoration` from all eight themes (no other use). Nothing changes on
screen (profile, settings, AI settings headline).

### P4 (workplace rest)

Produced mechanically like P3: every touched stylesheet compiled from `origin/main` and from the branch, tokens resolved to px,
and every declaration whose value changed listed. All other P4 replacements are exactly on a step.

| File | Rule and property | Old | New |
|---|---|---|---|
| `workplace/dashboard` | `.tile` padding | `18px 20px` | `20px` (`--space2xl`, block +2) |
| `workplace/dashboard` | `.tile-title` padding-bottom | 10px | 12px |
| `workplace/dashboard` | `.legend` gap / `.account-grid` gap | 18px / 14px | 20px / 16px |
| `workplace/dashboard` | `.top-note` padding-inline-start | 10px | 12px |
| `workplace/dashboard` | `.pill` padding-block | 1px | 2px |
| `workplace/dashboard` | `.account-count` padding-inline | 5px | 6px |
| `workplace/dashboard` | `.tile` border-radius | 5px | 6px |
| `workplace/dashboard` | `.stack`, `.top-note` border-radius | 4px | 6px |
| `workplace/dashboard` | `.pill` border-radius | 10px | `--radiusPill`: fully rounded; the pill is about 22px high, so the ends round by about 1px more |
| `workplace/dashboard` | `.account-count` border-radius | 10px | `--radiusPill` (unchanged on the 20px badge) |
| `workplace/dashboard` | `.hero-icon` font-size | 1.6rem (25.6px) | 24px `--fontSizeKeyFigureIcon` |
| `workplace/dashboard` | `.account-count` font-size | 0.7rem (11.2px) | 11px |
| `workplace/messages` | `.legend` border-radius | 5px | 6px |
| `workplace/messages` | `.state` chip padding-inline | 10px | 12px |
| `workplace/notes` | `.note-card` border-radius | 5px | 6px |
| `workplace/notes` | `.note-head` padding-bottom / `.note-foot` padding-top | 15px / 14px | 16px / 16px |
| `workplace/notes` | `.note-title` font-size | 20px | 18px `--fontSizeTitle` (no step at 20px; -2) |
| `workplace/notes` | chips (`.importance`, `.kind`, `.without-ai`, `.app-badge`, `.state-reason`, `.deadline`) padding-inline | 10px | 12px |
| `workplace/notes` | `.gist-verbatim` padding-inline-start | 10px | 12px |
| `workplace/notes` | `.list-head-with-bulk` padding-inline-end (room for the 34px bulk button and its gap) | 42px | 40px `--space5xl` |
| `workplace/notes/keyboard/note-shortcuts-dialog` | `kbd` border-radius / font-size | 4px / 0.9em (12.6px in the 14px dialog) | 6px / 13px |
| `workplace/run` | `.counter-list li` border-radius | 5px | 6px |
| `workplace/speech/speech-microphone-test-card` | `.meter` gap | 3px | 4px |
| `workplace/speech/speech-microphone-test-card` | `.result` padding-block / border-radius | 10px / 5px | 12px / 6px |
| `workplace/vault/vault-settings-card` | `.pairing-code` font-size (owner decision P4-1) | 1.75rem (28px) | 32px `--fontSizeDisplay`, like the other displayed codes (+4px, approved; local rule kept: no frame, not bold) |

### Removed without a visible change

- `standard-styles/standard-home-page.scss`: the address nav, info and invoice container rules (no Distill template uses them,
  including the collapsible nav with its `1060px`-style margins); with them the `nav-collapse.scss` partial was deleted.
- `standard-styles/modal-buttons.scss`: the declarations the six dialog buttons share are written once in a selector list (the
  effective declarations per selector were compared before and after: identical). The partial is emitted into every dialog, and
  the longer token names had pushed eleven dialog stylesheets over the 8 kB component budget; the largest is now 7.5 kB again.
- `surface/briefing`: banner and panel took `var(--bs-border-color)` and `var(--bs-body-bg)`; `src/styles.scss` sets those two to
  `--cardBorderColor` and `--backgroundColorCard` in a `:root` block after Bootstrap, and no theme or `data-bs-theme` overrides
  them, so `.surface-panel` with the card tokens paints the same colours.
- `colors.scss`: `` deleted (no use left); `--dangerActionColor` interpolates ``.
- `surface/_layout.scss`: the assistant bar spacing variables and the Sass height sum (replaced by tokens and the shell calc).
- P3, `standard-styles/standard-modal.scss` and `standard-card-interior.scss`: now global, and only the rules a template uses are
  left (dialog frame; card header and divider line). Removed because no template in the app uses the class: `.error-message`,
  `.red-font`, `.blue-font`, `.darkgrey-font`, `.radio-group`, `.row-line-modal*`, `.gap-modal`, `.first-modal`,
  `.container-header-modal`, `.font-underline`, `.color-red`, `.color-blue`, `.ownStyle-*`, the `.modal-body .form-group` block
  (no dialog uses `.form-group`), `.header-container`, `.container-subline*`, `.settings-hint`, `.hint-text`, `.status-text-*`,
  `.container-card` and the card `.first`. So the P2 snap rows for `.error-message` (radius, padding, theme colour), the
  `-font` margins, `.row-line-modal*`, `.gap-modal`, the form-control radius and the card `.first` padding never reached the screen.
  `.modal-header .close` and `.modal-header .filler` went too: no dialog has a `.close` element, and the one `.filler` in a dialog
  header (`provider-discover-dialog`) is an empty span that the global `.filler` of `src/styles.scss` already stretches. As a
  global, the card `.first` would have hit the sign-in, setup, legal, profile and settings pages, and the `.form-group` block the
  inputs of child components inside dialogs; removing them avoids that. The P2 snap rows of these rules are marked "never on
  screen".
- P3, `::ng-deep .modal-content` in `standard-modal.scss`: the same three declarations as `.modal-content` in `src/styles.scss`.
- P3, the bare `button` and `span[type="button"]` rules (`appearance: none`) of `standard-card-interior.scss`: a global bare
  element rule would reach every button and loses to Bootstrap's `[type=button]` anyway; every card button is styled (`.btn`,
  icon command), and a styled background or border already turns the native look off. Expected without effect; not checked in
  a browser.
- P4, `profile-passkeys`: the duplicate `@use` of `standard-card-interior.scss` is gone; the same declarations come from the
  global `.container-header` and `.container-line` (its own `.container-header { margin: 0 }` stays).
- P4, `workplace/_page.scss`: the Sass variables `$main-padding-block` and `$main-padding-inline` are gone; `notes` writes the
  sticky offset, margin and padding with `--spaceXl` and `--space3xl`, the values the shell padding uses.
- P4, the Sass spacing and colour variables of `dashboard`, `notes` and `note-state-tabs`; the active tab fill of
  `note-state-tabs` (a `color-mix()` of two theme colours, no literal) is written out in its two declarations.
- P3, `modal-buttons.scss` is no longer pulled in by `standard-modal.scss`: each dialog or card that uses a footer button class
  `@use`s it directly (as the profile cards already did). Components that never had it keep not having it: the sign-in pages,
  `recovery-codes-list`, `sign-in-halt-release`, the assistant and channel bubbles, `run`, `notes`, `messages`, `sync-log-card`,
  `accounts-card` and `speech-microphone-test-card` use `normal-btn` or `save-btn` with the global `.btn` look only. Kept per
  component on purpose: as a global class `.save-btn` would lose to `.btn.btn-primary` of `standard-button.scss` (fixed 40px
  height, `nowrap`) and would reach all those buttons. `profile-pending-changes`,
  `model-sync-result-dialog` and `mcp-key-dialog` use no such class and lost the import.

## Packages and status

Allowlist counts are declarations (scss), style attributes or bindings (html, inline templates) and inline styles blocks (ts).

| Package | Scope | Files / count at start | Status |
|---|---|---|---|
| P1 | Tokens, guard with exact shrink-only allowlist, pilots: `security-banner.scss`, `_page.scss`, `owner-notification-settings-card`, plus `standard-icon-command.scss` and `src/styles.scss` | 138 / 1138 before, 133 / 1101 after | done |
| P2 | `presentation/surface`, `presentation/shared`, `presentation/icons` (inline `styles:` and `[style.color]` of 10 icon components), `presentation/toast`, `presentation/auth`, `presentation/legal`; all of `assets/standard-styles`; radius merge; guard extended by `letter-spacing`, `text-shadow`, `stroke-width` | 46 / 265 (app) + 13 / 238 (standard-styles); 74 / 603 after | done |
| P3 | Workplace part A: `ai-settings`, `mailboxes`, `mcp`, `owner-notifications` (pairing), `profile` without `profile-passkeys`; `standard-modal.scss` and `standard-card-interior.scss` made global; global `input.code-input` | 54 / 355 (plus `profile-passkeys` 12, moved to P4); 21 / 248 after | done |
| P4 | Workplace rest: `dashboard`, `notes`, `run`, `vault`, `messages`, `settings`, `sender-block`, `speech`, `private-destinations`, and `profile/profile-passkeys` (moved from P3: it was being changed in parallel); tokens `--space6xl`, `--pageInsetWide`, `--borderWidthAccent`, `--focusRingWidthStrong`, `--fontSizeKeyFigure`, `--fontSizeKeyFigureIcon`; dead headline decoration removed | 21 / 248; 0 / 0 after, allowlist file deleted | done |

The guard extension raised five workplace entries by one each (one `letter-spacing` literal each: `discourse-add-dialog`,
`linked-device-link-dialog`, `telegram-sign-in-dialog`, `profile-home`, `vault-settings-card`). That is the only time the
allowlist grew: the rule widened, the files did not get worse. The tokens they need (`--letterSpacingCode`,
`--letterSpacingCaps`, and `--fontSizeDisplay` for the 2rem codes) exist now.

Since P4 the guard has no allowlist: the test "finds no literal look value and no inline style in any scanned file" fails on
the first literal anywhere under `src`. A new literal is migrated, never exempted; a permanent exception is added to
`NAMED_STYLE_EXCEPTIONS` or `PERMITTED_STYLE_BINDINGS` in `src/app/testing/style-tokens.testing.ts` with its reason, and to the
table above.

## Done after P4 (2026-12-13, owner: finish everything that is still open)

- **`profile-passkeys` row divider:** `.passkey-row` draws its bottom border in `var(--colorLine)` (it was
  `var(--colorBorder, transparent)`, and `--colorBorder` is defined nowhere). **Visible:** a thin line in the theme's line colour
  now separates the passkeys (owner decision 2026-12-13); `--colorLine` exists in all eight themes.
- **Guard for undefined custom properties:** see the rule above. Its first run found 81 references in 61 stylesheets (besides the runtime properties now named in the list), all fixed:

  | Was | Now | Visible change |
  |---|---|---|
  | `--colorBorder` (passkey divider) | `--colorLine` | yes, the divider appears |
  | `--bs-danger` (field errors, dialog errors, 61 places) | `--colorInvalid` | none (`#dc3545` both, constant in every theme) |
  | `--bs-border-radius` (password input), `--bs-pagination-border-radius` (pagination) | `--radiusMd` | none (0.375rem = 6px; the pagination has no size class) |
  | `--bs-font-monospace` (code input, manual keys, recovery codes, chat code) | `--fontFamilyMono`, now Bootstrap's monospace stack | none (`--fontFamilyMono` had no user and took over the same stack) |
  | `--bs-success` (sign-in cancel done, channel connected, playbook step done) | `--alertSuccessText` | light theme `#198754` to `#155724` (darker green, as the "done" status of the Microsoft sign-in already was); dark themes get their readable light green instead of the dark Bootstrap green |
  | `--bs-warning` (stripe of the domain warning in "hide sender") | `--colorWarning` | `#ffc107` to `#f59e0b` (amber), follows the theme |
  | `--bs-danger-text-emphasis` (briefing banner error) | `--alertDangerText` | light theme `#58151c` to `#721c24`; dark themes no longer show dark red on the dark banner |
  | `var(#{$sticky-height-variable}, 0px)` (notes) | `var(--notes-sticky-height, 0px)` | none |

- **Repeated looks made global:** `standard-chip.scss` (`.chip`: the bordered label of the notes importance, kind, without-AI,
  app, state reason and deadline labels and of the message state) and `standard-list-editor.scss` (then with `.list-load-state`,
  `.list-editor`, `.list-editor-commands`, `.list-field-error`, `.list-error-text`; the load state and field error classes were
  replaced later by the global ones, see "Field error and load state made global") used by `sender-block`,
  `private-destinations` and `speech-glossary`. The per-component copies are gone; the components keep only their variant colours
  (`.importance-high`, `.state-waiting`, ...) and `messages` its `display: inline-block`. In the compiled CSS `.chip` is (0,1,0) and
  a variant such as `.importance-high[_ngcontent-…]` (0,2,0), so the variant colours win as before. The editor field errors used to
  take their top margin from the global `.field-error` of `styles.scss`; `.list-field-error` carries the same margin. **Visible:**
  only the speech glossary editor, which now wraps an overlong unbroken word (`overflow-wrap: anywhere`, as the other two editors
  already did).
- **Notes sticky head and the shell padding:** the shell's scrolling main area and `.notes-sticky` both use the tokens
  `--shellPaddingBlock` (`--spaceXl`) and `--shellPaddingInline` (`--space3xl`) in `standard-tokens.scss`; the guard
  `src/app/shell-padding-shared.guard.spec.ts` reads both stylesheets and fails when one of them stops using the tokens. No
  visible change.
- **Old icon button forms:** the dashboard tile retry ("Erneut laden"), "Neue Notizen ansehen" and "Als gesehen markieren" are
  `appIconCommand` buttons now (same 34px round look and 16px icon); the Microsoft sign-in dialog shows "Erneut prüfen" (magnifying
  glass) and "Neu starten" (step back to the start) as icon commands with the attention tone in the dialog body, like the link
  dialogs. **Visible:** the two sign-in commands were text buttons ("Neu starten" sat in the footer next to "Schliessen", and
  stayed there while the dialog was closing; the icon commands are hidden while it closes); the
  link to the notes at the end of a row of "Wichtigste Notizen" stays a link with the round look (the directive is for buttons).

- **Owner decisions recorded (2026-12-13):** the modal buttons stay `@use`d per component (`modal-buttons.scss`), they are not
  made global; so the security banner keeps its own stylesheet with the button rules. The P4 tokens `--fontSizeKeyFigure` (40px)
  and `--fontSizeKeyFigureIcon` (24px) of the dashboard key figure tiles and the 3px note focus ring `--focusRingWidthStrong` are
  accepted as they are.
- **Field error and load state made global:** `standard-field-feedback.scss` holds `.field-error` (min height 1.5em,
  `margin-top: var(--spaceXs)`, `--colorInvalid`, and `.error-text` inside it with `margin: 0 0 var(--spaceXs)`) and `.load-state`
  (min height 1.5em, `--colorInactive`). It replaces the global `.field-error` of `src/styles.scss` (which coloured with
  `--standartRedColor`), the copies in 37 component stylesheets plus `.pairing-error`, the `.load-state` copies in five cards and `.list-field-error`,
  `.list-error-text` and `.list-load-state` of `standard-list-editor.scss` (the three list templates and two specs use the global
  names now; `owner-notification-pairing` renamed `.pairing-error` to `.field-error`). What stays local is only a real variant:
  `margin-top: var(--spaceMd)` in the seven add and link dialogs (Discourse, Hacker News, linked device, mailbox, Mastodon,
  Misskey, Slack), that plus `text-align: center` in the picture crop dialog, and `.field-error:empty { display: none }` in the
  provider discovery dialog. In the compiled CSS the global `.field-error` is (0,1,0) and `.field-error .error-text` (0,2,0); a
  local variant such as `.field-error[_ngcontent-…]` is (0,2,0) and wins its one property. The colour of the old global rule
  reached no text on screen (every user overrode it, the Telegram dialog coloured its messages itself), so the red does not change; its
  4px top margin already applied to every copy that set no margin of its own, so those dialogs and cards do not move either.
  **Visible:**

  | Where | Was | Now |
  |---|---|---|
  | profile, linked devices: the error line | `--alertDangerText` (light `#721c24`), no reserved line | `--colorInvalid` (`#dc3545`) like every other field error; one empty line kept free, so the button under it sits about 21px lower |
  | Telegram sign-in dialog: the messages | 4px above each message | 4px under each message: the first one stays where it was (its top margin used to collapse with the region's), the region grows 4px under the last one |
  | notification pairing: the error line | no top margin | 4px top margin |
  | Mastodon and Slack add and token dialogs: the refusal message (child component) | Bootstrap paragraph margin, 16px under | 4px under, like the messages beside it |

- **Guard extended:** `font-family`, `background-image`, `border-spacing`, `scroll-margin*` and `scroll-padding*` are guarded now.
  Findings, all fixed: `font-family: monospace` in the device code, Discourse, Mastodon and Slack add dialogs became
  `var(--fontFamilyMono)` (**visible:** Bootstrap's monospace stack instead of the browser's default monospace font, the typeface
  may differ by browser); the body font `"Roboto", sans-serif` of `src/styles.scss` became the new token `--fontFamilyBase` (no
  visible change); the sign-in background photo in `presentation/auth/_auth-card.scss` is a named exception (see above). No
  `border-spacing`, and the one `scroll-margin-top` (notes) already used tokens.

## Open points

- **Global classes and partials:** a global rule has no attribute selector: a component rule with one class still wins, but a
  template class of the same name in any component gets the global look, so check new class names against `.modal-*`,
  `.container-header`, `.container-line`, `.surface-panel`, `.floating-bubble`, `.user-code`, `input.code-input`, `.chip`,
  `.list-editor*`, `.field-error` (and `.error-text` inside it, which also reaches a child component's `.error-text`) and
  `.load-state`.
- **Not checked in a browser:** P4 and the changes after it were verified by compiling the stylesheets and the specs, not on
  screen; in particular the 32px pairing code on a narrow vault card, the dashboard tiles with the 20px padding, the passkey divider
  in the dark themes, the icon commands of the Microsoft sign-in dialog, the field error changes listed under "Field error and
  load state made global" and the monospace stack in the four dialogs.
- **Guard limits:** a Sass variable is counted where a guarded property uses it, not where it is defined; literals passed as
  mixin arguments, static `host: { style: ... }` attributes, SVG presentation attributes (`fill="#f00"`, `stroke-width="2"`) and
  runtime style writes in TypeScript (today only `transform` and custom properties) are not seen. The custom property check reads
  stylesheets only: a `var()` in a template or a TypeScript string is not checked, and a property of `FOREIGN_CUSTOM_PROPERTIES`
  counts as defined in every stylesheet, not only below the component that defines it. A repeated block (such as the old
  field error copies) is not detected; only literals are.

## Final token list (2026-12-13, after P4 and the follow-ups)

| Family | File | Tokens |
|---|---|---|
| Spacing | `standard-tokens.scss` | `--space2xs` 2px, `--spaceXs` 4px, `--spaceSm` 6px, `--spaceMd` 8px, `--spaceLg` 12px, `--spaceXl` 16px, `--space2xl` 20px, `--space3xl` 24px, `--space4xl` 32px, `--space5xl` 40px, `--space6xl` 48px |
| Insets | `standard-tokens.scss` | `--cardInset` 30px, `--pageInsetWide` 80px, `--shellPaddingBlock` (= `--spaceXl`), `--shellPaddingInline` (= `--space3xl`) |
| Corner radius | `standard-tokens.scss` | `--radiusXs` 2px, `--radiusMd` 6px, `--radiusLg` 8px, `--radiusXl` 12px, `--radius2xl` 16px, `--radiusPill` 999px |
| Border width | `standard-tokens.scss` | `--borderWidthThin` 1px, `--borderWidthThick` 2px, `--borderWidthAccent` 3px, `--borderWidthHeavy` 4px |
| Focus | `standard-tokens.scss` | `--focusRingWidth` 2px, `--focusRingWidthStrong` 3px, `--focusRingOffset` 2px, `--focusHaloWidth` 4px |
| Shadow | `standard-tokens.scss` | `--shadowRaised`, `--shadowFloating`, `--shadowOverlay`, `--shadowScrim` |
| Font size | `typography.scss` | `--fontSizeKeyFigure` 40px, `--fontSizeDisplay` 32px, `--fontSizeCodeInput` 24px, `--fontSizeKeyFigureIcon` 24px, `--fontSizeHeadline` 23px, `--fontSizeTitle` 18px, `--fontSizeCardHeader` 16px, `--fontSizeBase` 14px, `--fontSizeLabel` 13px, `--fontSizeSmall` 12px, `--fontSizeXSmall` 11px, `--fontSizeTiny` 10px, `--fontSizeMicro` 9px |
| Letter spacing | `typography.scss` | `--letterSpacingCaps` 0.5px, `--letterSpacingCode` 0.15em |
| Font family | `typography.scss` | `--fontFamilyBase` (`"Roboto", sans-serif`), `--fontFamilyMono` (Bootstrap's monospace stack) |
| Other | `typography.scss` | `--controlHeight` 38px |
| Colour | `color-themes.scss` | per theme; constant colours in the base `:root` (see "Colour tokens added in P2") |
