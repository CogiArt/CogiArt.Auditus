# Style tokens: one consistent look

Owner decision of 2026-12-13. This file is the plan and the status of the migration; the guard
`Klacks.Distill.Ui/src/app/style-tokens-only.guard.spec.ts` enforces the rule.

## Rule

- **Layout may stay local** in a component stylesheet: grid, flex, `width`/`height` and their min/max, `position`, `inset`,
  `top`/`left`, `z-index`, `overflow`, media and container query breakpoints.
- **Values come only from global tokens** (CSS custom properties): `margin*`, `padding*`, `gap`/`row-gap`/`column-gap`,
  `border-radius*`, the width part of `border*`, `outline`/`outline-width`/`outline-offset`, `box-shadow`, `text-shadow`,
  `font-size`, `letter-spacing`, `stroke-width` and the colours (`color`, `background`, `background-color`, `border*-color`,
  `outline-color`, `fill`, `stroke`).
- **A look repeated in several components becomes a global class** in `Klacks.Distill.Ui/src/assets/standard-styles/`, loaded
  once by `src/styles.scss` (a global class has no attribute selector, so a component rule still wins where it must).
- **No formatting in HTML or TypeScript:** no `style=` attribute, no `[ngStyle]`/`[style]`, no `[style.*]` binding except the
  permitted runtime bindings below, no inline `styles:` in `@Component`, no host style binding.

Allowed values in a guarded property: `0` (with or without unit), `auto`, `none`, `inherit`, `initial`, `unset`, `currentColor`,
`transparent`, border styles (`solid`, `dashed`, ...), percentages, unitless numbers, `var(--token)` and `calc()`/`min()`/
`max()`/`clamp()`/`color-mix()` built only from those. Not allowed: any non-zero number with a unit (`px`, `rem`, `em`, `vh`, `ch`, ...), hex colours,
`rgb()`/`hsl()`, colour names, Sass variables or functions (`$x`, `colors.$x`, `#{...}`, `rgba($x, ...)`), and a literal hidden in
a `var()` fallback (`var(--x, #ced4da)` counts as a literal). A local custom property outside the token files may
not hold a literal length or colour either (`--pad: 13px` counts). A `var()` of a spacing, radius, border, focus, shadow, font
size or letter spacing token must name a token that `standard-tokens.scss` or `typography.scss` defines (a misspelt name is
dropped silently by the browser).

`stroke-width` written as an SVG presentation attribute (`stroke-width="2"` in an icon template) is icon geometry in viewBox
units and is not scanned; a unitless `stroke-width` in a stylesheet is allowed as well.

### Token files (excluded from the guard)

| File | Holds |
|---|---|
| `src/assets/standard-styles/standard-tokens.scss` | spacing, radius, border width, focus ring and halo, shadow |
| `src/assets/standard-styles/typography.scss` | font sizes `--fontSize*`, letter spacings `--letterSpacing*`, `--controlHeight` |
| `src/assets/standard-styles/color-themes.scss` | colours per theme; constant colours in the base `:root` only |
| `src/assets/standard-styles/colors.scss` | Sass colour variables that feed `color-themes.scss` |

All `:root` token files are global-only partials (`color-themes-global-only.guard.spec.ts`), loaded once by `src/styles.scss`.
Since 2026-12-13 every file in `standard-styles` is Distill's own (derived from Klacks.Ui, no longer byte-identical).

### Named exceptions (permanent)

| File | What | Why |
|---|---|---|
| `presentation/shared/qr-code/qr-code.component.scss` | `fill: #ffffff`, `fill: #000000` | a QR code must be black on white in every theme |
| `src/styles.scss` | `margin: -1px` in `.sr-only` | visually-hidden pattern, not a look |
| `workplace/dashboard/dashboard.component.html` | `[style.flex-grow]` | share of a progress bar part is data |
| `workplace/profile/profile-picture-crop-dialog/...component.html` | `[style.width.px]`, `[style.height.px]` | crop viewport sized at runtime |

### Global classes

| Class | File | Look | Used by |
|---|---|---|---|
| `.surface-panel` | `standard-styles/standard-surface.scss` | thin card border, `--radiusLg`, card background | assistant action card, assistant transcript, briefing banner, briefing panel |
| `.floating-bubble` | `standard-styles/standard-surface.scss` | thin card border, `--radius2xl`, card background, `--shadowRaised` | assistant greeting bubble, channel setup bubble |
| icon commands | `standard-styles/standard-icon-command.scss` | round icon buttons (P1) | all icon commands |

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
| `--cardInset` | 30px: inline inset of card content, from the Klacks.Ui card interior (40 uses, not snapped to 32) |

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
| `--focusRingWidth` | 2px (outline width of the focus ring) |
| `--focusRingOffset` | 2px (outline offset of the focus ring) |
| `--focusHaloWidth` | 4px: spread of the soft focus shadow around a control or button (Bootstrap's 0.25rem) |

3px and 4px accent bars are decided in the package that meets them (none was in P2).

### Shadow

Histogram: `0 2px 10px rgb(0 0 0 / 14%)` 4, single uses of `0 4px 8px 15%`, `0 4px 12px 15%`, `0 4px 16px 18%`,
`0 6px 16px 40%`. Rings (`0 0 0 2px var(--x)`) need no shadow token: they become `0 0 0 var(--borderWidthThick) var(--x)`.

| Token | Value |
|---|---|
| `--shadowRaised` | `0 2px 10px rgb(0 0 0 / 14%)` |
| `--shadowFloating` | `0 4px 12px rgb(0 0 0 / 15%)` |
| `--shadowOverlay` | `0 6px 16px rgb(0 0 0 / 40%)` |

### Font size (`typography.scss`)

`--fontSizeDisplay` 32px (new in P2: one-time codes to read off the screen and type elsewhere; the device code dialog now, the
Discourse and linked-device dialogs in P3), `--fontSizeHeadline` 23px, `--fontSizeTitle` 18px, `--fontSizeCardHeader` 16px,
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
| 1px border | `--borderWidthThin` |
| 2px border | `--borderWidthThick` |
| 2px outline / outline-offset | `--focusRingWidth` / `--focusRingOffset` |
| 0.25rem focus shadow spread | `--focusHaloWidth` |
| 23/18/16/14/13/12/11/10/9px font size | `--fontSizeHeadline` ... `--fontSizeMicro` |
| radius that equals half the height | `--radiusPill` |

Snaps (max ±2px), every one listed in the snap list below. **Ties round up** (as P1 did with `10px 14px` to `12px 16px`):
10px to 12, 14px to 16, 15px to 16, 25px to 24, 3px to 4, 5px to 6, 18px to 20, 22px to 24, 1px spacing to 2;
radius 4px and 5px to 6 (owner decision); `em` font sizes to the nearest step at the inherited size.

**Values more than 2px away from every step** are written as a `calc()` of tokens, which is lossless and guard-legal, or snapped
by at most 2px when that lands on a step; none needed a new spacing step. The calc cases (for a later owner look):

| File | Property | Value | Written as |
|---|---|---|---|
| `legal/third-party-licences` | `h2` margin-top | 28px | `calc(var(--space3xl) + var(--spaceXs))` |
| `shared/settings-section-header` | padding-top | 48px | `calc(var(--space5xl) + var(--spaceMd))` |
| `standard-styles/standard-home-page.scss` (>= 1370px) | `.container-headline` padding-inline-start, `.first` margin-inline-start | 80px | `calc(2 * var(--space5xl))` |
| `standard-styles/standard-home-page.scss` (>= 1370px) | `.container-headline` padding-top | 70px | `calc(var(--space5xl) + var(--cardInset))` |
| `surface/shell` | `.shell-main` padding-bottom | 84px (page padding plus assistant bar height) | `calc(var(--spaceXl) + var(--controlHeight) + 2 * (var(--spaceSm) + var(--borderWidthThin) + var(--spaceMd)))` |
| `surface/assistant-bar` | `.bar-row` border-radius | 24px | `calc(2 * var(--radiusXl))` |
| `standard-styles/guide-highlight.scss` | halo spread / outline-offset | 6px / 4px | `calc(var(--focusHaloWidth) + var(--focusRingWidth))` / `calc(2 * var(--focusRingOffset))` |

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
| `standard-styles/standard-modal.scss` (32 users) | `.modal-body .form-group .form-control`, `.error-message` | 4px | 6px |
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
| `auth/_auth-card.scss` (8 users) | `.first` padding-inline (wide screens) | 50px | 48px = `calc(var(--space5xl) + var(--spaceMd))` (-2) |
| `legal/third-party-licences` | `h2` margin-bottom / `h3` margin-top | 10px / 22px | 12px / 24px |
| `standard-styles/standard-modal.scss` (32 users) | `.modal-header`, `.modal-footer` padding-block | 15px | 16px |
| `standard-styles/standard-modal.scss` | `.error-message` padding | `10px 14px` | `12px 16px` |
| `standard-styles/standard-modal.scss` | `.red-font`, `.blue-font`, `.darkgrey-font` margin-top | 10px | 12px |
| `standard-styles/standard-modal.scss` | `.row-line-modal`, `-inline`, `-inline1` margin-top | 5px | 6px |
| `standard-styles/standard-modal.scss` | `.gap-modal` padding-inline-end | 10px | 12px |
| `standard-styles/standard-button.scss` | `.btn` variants padding-inline | 18px | 20px |
| `standard-styles/standard-controls.scss` | `.checkbox-label` padding-inline-end | 25px | 24px |
| `standard-styles/pagination.scss` | `.maxSize-selection` margin-inline-end / margin-top | 10px / 3px | 12px / 4px |
| `standard-styles/pagination.scss` | `.entry-row` padding-inline-end | 1px | 2px |
| `standard-styles/standard-card-interior.scss` (26 workplace cards) | `.container-header` padding-top, `.container-line` margin-top | 25px | 24px |
| `standard-styles/standard-card-interior.scss` (26 workplace cards) | `.first` padding-top | 10px | 12px |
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
| `standard-styles/standard-modal.scss` (32 users) | `.modal-header .close` | 24px | 23px |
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
| `standard-styles/standard-modal.scss` (32 users) | `.error-message` background and text | fixed `red` (10% background) | `--standartRedColor`: differs in dark, high-contrast, blue, warm, oled and dimmed |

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

## Packages and status

Allowlist counts are declarations (scss), style attributes or bindings (html, inline templates) and inline styles blocks (ts).

| Package | Scope | Files / count at start | Status |
|---|---|---|---|
| P1 | Tokens, guard with exact shrink-only allowlist, pilots: `security-banner.scss`, `_page.scss`, `owner-notification-settings-card`, plus `standard-icon-command.scss` and `src/styles.scss` | 138 / 1138 before, 133 / 1101 after | done |
| P2 | `presentation/surface`, `presentation/shared`, `presentation/icons` (inline `styles:` and `[style.color]` of 10 icon components), `presentation/toast`, `presentation/auth`, `presentation/legal`; all of `assets/standard-styles`; radius merge; guard extended by `letter-spacing`, `text-shadow`, `stroke-width` | 46 / 265 (app) + 13 / 238 (standard-styles); 74 / 603 after | done |
| P3 | Workplace part A: `ai-settings`, `mailboxes`, `mcp`, `owner-notifications` (pairing), `profile` | 54 / 367 | open |
| P4 | Workplace rest: `dashboard`, `notes`, `run`, `vault`, `messages`, `settings`, `sender-block`, `speech`, `private-destinations` | 20 / 236 | open |

The guard extension raised five workplace entries by one each (one `letter-spacing` literal each: `discourse-add-dialog`,
`linked-device-link-dialog`, `telegram-sign-in-dialog`, `profile-home`, `vault-settings-card`). That is the only time the
allowlist grew: the rule widened, the files did not get worse. The tokens they need (`--letterSpacingCode`,
`--letterSpacingCaps`, and `--fontSizeDisplay` for the 2rem codes) exist now.

Notes for the next packages:

- **Card interior and modal partials:** `standard-card-interior.scss` (26 users) and `standard-modal.scss` (32 users) are migrated
  but still `@use`d by each component and so emitted once per component. Turning them into global classes means touching every
  workplace user and checking selectors like the bare `button` rule against Bootstrap; do it in P3/P4 together with those files.
- **Security banner:** kept as the one stylesheet shared by the three banner components (it is the only place of that look). It
  `@use`s `modal-buttons.scss`, which `src/styles.scss` does not load; moving the banner to a global class would have to bring
  the button rules along.
- **Sass layout variables:** `_page.scss` still defines `$main-padding-block` (16px) and `$main-padding-inline` (24px); only
  `notes` (P4) uses them now. When it migrates, use `--spaceXl` / `--space3xl` (`calc()` for sums and negations) and delete them.
- **Codes in P3/P4:** `discourse-add-dialog` and `linked-device-link-dialog` show codes at 2rem (`--fontSizeDisplay`), `vault`
  at 1.75rem (28px, no step: snap to 32 is +4, so either a calc or an owner decision), `telegram-sign-in-dialog` types them at
  1.5rem (24px, no font step).
- **Guard limits:** the allowlist counts per file, so in a not yet migrated file one literal can be swapped for another without
  the count changing; reviews have to catch that until the file is migrated. A Sass variable is counted where a guarded property
  uses it, not where it is defined; literals passed as mixin arguments, static `host: { style: ... }` attributes, SVG presentation
  attributes (`fill="#f00"`, `stroke-width="2"`) and runtime style writes in TypeScript (today only `transform` and custom
  properties) are not seen. The guard does not check that a colour custom property is defined; P2 checked its new uses by hand.
- **Still not guarded:** `border-spacing`, `scroll-margin*`, `background-image` (owner decided only on `letter-spacing`,
  `text-shadow` and `stroke-width`).
- After migrating a file, lower or delete its entry in `src/app/testing/style-tokens-allowlist.testing.ts`; the guard fails when a
  count shrinks without the allowlist being lowered, when a count grows and when a new file appears.
