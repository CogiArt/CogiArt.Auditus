# Style tokens: one consistent look

Owner decision of 2026-12-13. This file is the plan and the status of the migration; the guard
`Klacks.Distill.Ui/src/app/style-tokens-only.guard.spec.ts` enforces the rule.

## Rule

- **Layout may stay local** in a component stylesheet: grid, flex, `width`/`height` and their min/max, `position`, `inset`,
  `top`/`left`, `z-index`, `overflow`, media and container query breakpoints.
- **Values come only from global tokens** (CSS custom properties): `margin*`, `padding*`, `gap`/`row-gap`/`column-gap`,
  `border-radius*`, the width part of `border*`, `outline`/`outline-width`/`outline-offset`, `box-shadow`, `font-size` and the
  colours (`color`, `background`, `background-color`, `border*-color`, `outline-color`, `fill`, `stroke`).
- **A look repeated in several components becomes a global class** in `Klacks.Distill.Ui/src/assets/standard-styles/`, loaded
  once by `src/styles.scss` (a global class has no attribute selector, so a component rule still wins where it must).
- **No formatting in HTML or TypeScript:** no `style=` attribute, no `[ngStyle]`/`[style]`, no `[style.*]` binding except the
  permitted runtime bindings below, no inline `styles:` in `@Component`, no host style binding.

Allowed values in a guarded property: `0` (with or without unit), `auto`, `none`, `inherit`, `initial`, `unset`, `currentColor`,
`transparent`, border styles (`solid`, `dashed`, ...), percentages, unitless numbers, `var(--token)` and `calc()`/`min()`/
`max()`/`clamp()`/`color-mix()` built only from those. Not allowed: any non-zero number with a unit (`px`, `rem`, `em`, `vh`, `ch`, ...), hex colours,
`rgb()`/`hsl()`, colour names, Sass variables or functions (`$x`, `colors.$x`, `#{...}`, `rgba($x, ...)`), and a literal hidden in
a `var()` fallback (`var(--x, #ced4da)` counts as a literal). A local custom property outside the token files may
not hold a literal length or colour either (`--pad: 13px` counts). A `var()` of a spacing, radius, border, focus or shadow
token must name a token that `standard-tokens.scss` defines (a misspelt name is dropped silently by the browser).

### Token files (excluded from the guard)

| File | Holds |
|---|---|
| `src/assets/standard-styles/standard-tokens.scss` | spacing, radius, border width, focus ring, shadow (new) |
| `src/assets/standard-styles/typography.scss` | font sizes `--fontSize*`, `--controlHeight` (existing) |
| `src/assets/standard-styles/color-themes.scss` | colours per theme (existing) |
| `src/assets/standard-styles/colors.scss` | Sass colour variables that feed `color-themes.scss` (existing) |

All `:root` token files are global-only partials (`color-themes-global-only.guard.spec.ts`), loaded once by `src/styles.scss`.

### Named exceptions (permanent)

| File | What | Why |
|---|---|---|
| `presentation/shared/qr-code/qr-code.component.scss` | `fill: #ffffff`, `fill: #000000` | a QR code must be black on white in every theme |
| `src/styles.scss` | `margin: -1px` in `.sr-only` | visually-hidden pattern, not a look |
| `workplace/dashboard/dashboard.component.html` | `[style.flex-grow]` | share of a progress bar part is data |
| `workplace/profile/profile-picture-crop-dialog/...component.html` | `[style.width.px]`, `[style.height.px]` | crop viewport sized at runtime |

## Token scale

Chosen from a histogram of the literal values on `origin/main` (2026-12-13, 0/auto/none/%/inherit excluded, counted per literal).
Names follow the existing camelCase custom properties (`--fontSizeLabel`, `--controlHeight`) and the common t-shirt ladder
(`2xs`, `Xs`, `Sm`, `Md`, `Lg`, `Xl`, `2xl` ... as in Tailwind). The suffix is relative within its family only: `--spaceLg` is
12px, `--radiusLg` 8px. `--radiusCard` is a named step inside the radius ladder. Klacks.Ui has no spacing or radius
tokens, so there was nothing to align with.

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

| Token | Value |
|---|---|
| `--radiusXs` | 2px |
| `--radiusSm` | 4px |
| `--radiusCard` | 5px: cards, panels, empty states, table wrappers (Klacks.Ui home page and dashboard look) |
| `--radiusMd` | 6px (Bootstrap's `--bs-border-radius`) |
| `--radiusLg` | 8px |
| `--radiusXl` | 12px |

**Open owner decision:** 4px, 5px and 6px are three almost equal radii. Merging them into one (for example all to 6px like
Bootstrap's controls) is a visible ±1-2px change and is not done in P1.

### Border width, focus ring

Histogram: 1px 73 declarations, 2px 49 (mostly focus outlines `2px solid var(--colorFocus)`), 3px 3, 4px 3.

| Token | Value |
|---|---|
| `--borderWidthThin` | 1px |
| `--borderWidthThick` | 2px |
| `--focusRingWidth` | 2px (outline width of the focus ring) |
| `--focusRingOffset` | 2px (outline offset of the focus ring) |

3px and 4px (accent bars, 5 uses) are decided in the package that meets them.

### Shadow

Histogram: `0 2px 10px rgb(0 0 0 / 14%)` 4, single uses of `0 4px 8px 15%`, `0 4px 12px 15%`, `0 4px 16px 18%`,
`0 6px 16px 40%`. Rings (`0 0 0 2px var(--x)`) need no shadow token: they become `0 0 0 var(--borderWidthThick) var(--x)`.

| Token | Value |
|---|---|
| `--shadowRaised` | `0 2px 10px rgb(0 0 0 / 14%)` |
| `--shadowFloating` | `0 4px 12px rgb(0 0 0 / 15%)` |
| `--shadowOverlay` | `0 6px 16px rgb(0 0 0 / 40%)` |

The single uses `0 4px 8px 15%` and `0 4px 16px 18%` will be snaps to `--shadowFloating` in their package.

### Font size (existing, `typography.scss`)

`--fontSizeHeadline` 23px, `--fontSizeTitle` 18px, `--fontSizeCardHeader` 16px, `--fontSizeBase` 14px, `--fontSizeLabel` 13px,
`--fontSizeSmall` 12px, `--fontSizeXSmall` 11px, `--fontSizeTiny` 10px, `--fontSizeMicro` 9px. Literal histogram: 13px 22,
14px 5, 16px 4, 23px 2, 11px 2, 12px 1, 24px 1, plus 36 `em`/`rem` values. `rem` is lossless only at the 16px browser root;
`em` depends on the parent and is never lossless: every `em` font size is a snap.

## Mapping (old literal to token)

Lossless (exactly on a step, zero visual change):

| Old | Token |
|---|---|
| 2px | `--space2xs` / `--radiusXs` |
| 4px, 0.25rem | `--spaceXs` / `--radiusSm` |
| 5px (radius) | `--radiusCard` |
| 6px | `--spaceSm` / `--radiusMd` |
| 8px, 0.5rem | `--spaceMd` / `--radiusLg` |
| 12px, 0.75rem | `--spaceLg` / `--radiusXl` |
| 16px, 1rem | `--spaceXl` |
| 20px, 1.25rem | `--space2xl` |
| 24px, 1.5rem | `--space3xl` |
| 30px (spacing) | `--cardInset` |
| 32px, 2rem | `--space4xl` |
| 40px | `--space5xl` |
| 1px border | `--borderWidthThin` |
| 2px border | `--borderWidthThick` |
| 2px outline / outline-offset | `--focusRingWidth` / `--focusRingOffset` |
| 23/18/16/14/13/12/11/10/9px font size | `--fontSizeHeadline` ... `--fontSizeMicro` |

Snaps (max ±2px in P1), every one listed in the snap list below: 10px to 8 or 12, 14px to 12 or 16, 15px to 16, 25px to 24,
3px to 2 or 4, 5px spacing to 4 or 6, 18px to 16 or 20, `em` font sizes to the nearest step at the inherited size.

## Snap list (visible changes)

| Package | File | Property | Old | New |
|---|---|---|---|---|
| P1 | `presentation/surface/security-banners/security-banner.scss` | `.security-banner` padding | `10px 14px` | `var(--spaceLg) var(--spaceXl)` = 12px 16px (+2px each) |
| P1 | `presentation/surface/security-banners/security-banner.scss` | `.security-banner-title` font-size | `1.05em` (14.7px at the inherited 14px) | `var(--fontSizeBase)` = 14px (-0.7px) |

Everything else in P1 is lossless.

## Packages and status

Allowlist counts are declarations (scss), style attributes or bindings (html, inline templates) and inline styles blocks (ts).

| Package | Scope | Files / count at start | Status |
|---|---|---|---|
| P1 | Tokens, guard with exact shrink-only allowlist, pilots: `security-banner.scss`, `_page.scss`, `owner-notification-settings-card`, plus `standard-icon-command.scss` and `src/styles.scss` | 138 / 1138 before, 133 / 1101 after | done |
| P2 | `presentation/surface`, `presentation/shared`, `presentation/icons` (inline `styles:` and `[style.color]` of 10 icon components), `presentation/toast`, `presentation/auth`, `presentation/legal`; the copied files in `assets/standard-styles` | 46 / 265 (app) + 13 / 238 (standard-styles) | open |
| P3 | Workplace part A: `ai-settings`, `mailboxes`, `mcp`, `owner-notifications` (pairing), `profile` | 54 / 363 | open |
| P4 | Workplace rest: `dashboard`, `notes`, `run`, `vault`, `messages`, `settings`, `sender-block`, `speech`, `private-destinations` | 20 / 235 | open |

Notes for the next packages:

- **Byte-identity with Klacks.Ui:** the Ui README lists most `standard-styles` files as byte-identical copies of Klacks.Ui.
  Migrating them ends that; update the README table (and `docs/klacks-divergences.md` if it should list Ui files) in the same
  change. P1 touched only Distill's own `standard-icon-command.scss`.
- **Card interior:** `standard-card-interior.scss` and the `_page.scss` mixins are `@use`d by about 50 component stylesheets and so
  emitted once per component. Turning the card look into global classes belongs to P2 with the byte-identity decision.
- **Security banner:** kept as the one stylesheet shared by the three banner components (it is the only place of that look). It
  `@use`s `modal-buttons.scss`, which `src/styles.scss` does not load; moving the banner to a global class would have to bring
  the button rules along.
- **Sass layout variables:** `_page.scss` still defines `$main-padding-block` (16px) and `$main-padding-inline` (24px); they are
  used in Sass arithmetic in `shell`, `notes` and `assistant-bar`, whose declarations count in the allowlist. When those files
  migrate, replace the variables with the tokens (`calc()` for the sums and negations) and delete them.
- **Guard limits:** the allowlist counts per file, so in a not yet migrated file one literal can be swapped for another without
  the count changing; reviews have to catch that until the file is migrated. A Sass variable is counted where a guarded property
  uses it, not where it is defined; literals passed as mixin arguments, static `host: { style: ... }` attributes, SVG presentation
  attributes (`fill="#f00"`) and runtime style writes in TypeScript (today only `transform` and custom properties) are not seen.
- **Not guarded properties (open owner decision):** `letter-spacing` (2x `0.5px`), `text-shadow`, `border-spacing`,
  `stroke-width`, `scroll-margin*`, `background-image`. Decide whether they join the rule before P2.
- After migrating a file, lower or delete its entry in `src/app/testing/style-tokens-allowlist.testing.ts`; the guard fails when a
  count shrinks without the allowlist being lowered, when a count grows and when a new file appears.
