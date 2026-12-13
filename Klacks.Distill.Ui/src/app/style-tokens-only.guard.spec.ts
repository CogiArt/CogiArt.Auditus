// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: look values (spacing, corner radius, border width, outline, shadow, font size, letter spacing, stroke width, colour) come
 * only from the global tokens, and no template or component carries inline styles. Layout (grid, flex, width, height, position) may stay in a component.
 * Files not yet migrated are listed with their exact count in an allowlist that may only shrink; docs/style-tokens.md has the
 * rule, the token scale and the migration packages.
 */
import { existsSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { STYLE_TOKEN_ALLOWLIST } from './testing/style-tokens-allowlist.testing';
import {
  NAMED_STYLE_EXCEPTIONS,
  PERMITTED_STYLE_BINDINGS,
  TOKEN_DEFINITION_FILES,
  htmlStyleViolations,
  scanStyleTokenFiles,
  scssDeclarations,
  scanStyleTokenViolations,
  scssViolations,
  tsStyleViolations,
} from './testing/style-tokens.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const MIGRATED_FILES: readonly string[] = [
  'src/styles.scss',
  'src/assets/standard-styles/standard-icon-command.scss',
  'src/app/presentation/surface/security-banners/security-banner.scss',
  'src/app/presentation/workplace/_page.scss',
  'src/app/presentation/workplace/owner-notifications/owner-notification-settings-card.component.scss',
];
const RULE =
  'Values of margin, padding, gap, border-radius, border width, outline, box-shadow, text-shadow, font-size, letter-spacing, ' +
  'stroke-width and colours come only from the ' +
  'custom properties in src/assets/standard-styles (standard-tokens.scss, typography.scss, color-themes.scss); a look used by ' +
  'several components is a global class there. No style attribute, [ngStyle] or [style.*] binding in templates and no inline ' +
  'styles in components. See docs/style-tokens.md. After migrating a file, lower or remove its entry in ' +
  'src/app/testing/style-tokens-allowlist.testing.ts; never add one.';

const TOKEN_FILES: readonly string[] = ['src/assets/standard-styles/standard-tokens.scss', 'src/assets/standard-styles/typography.scss'];
const TOKEN_REFERENCE = /var\(\s*(--(?:space|radius|borderWidth|focus|shadow|cardInset|fontSize|letterSpacing)[\w-]*)/g;

const count = (css: string): number => scssViolations(css).length;
const source = (file: string): string => readFileSync(join(UI_ROOT, file), 'utf8');

describe('look values come only from the global style tokens', () => {
  const files = scanStyleTokenFiles(UI_ROOT);

  describe('scanner', () => {
    it.each([
      '.a { margin: 0 0 12px; }',
      '.a { padding-inline-start: 1.25rem; }',
      '.a { padding: 10vh; }',
      '.a { gap: 8px }',
      '.a { border-radius: 5px; }',
      '.a { border-bottom: 1px solid var(--cardBorderColor); }',
      '.a { outline-offset: 2px; }',
      '.a { box-shadow: 0 2px 10px rgb(0 0 0 / 14%); }',
      '.a { font-size: 1.05em; }',
      '.a { color: #dc3545; }',
      '.a { color: white; }',
      '.a { background-color: rgba(0, 0, 0, 0.5); }',
      '.a { border-color: var(--x, #ced4da); }',
      '.a { --pad: 13px; padding: var(--pad); }',
      '.a { --tint: #ff0000; }',
      '.a { letter-spacing: 0.15em; }',
      '.a { text-shadow: 0 1px 2px var(--x); }',
      '.a { stroke-width: 2px; }',
    ])('flags one literal look value in %s', (css) => {
      expect(count(css)).toBe(1);
    });

    it('finds token references case-sensitively, as the browser resolves them', () => {
      expect([...'.a { gap: var(--spaceMD); }'.matchAll(TOKEN_REFERENCE)].map((match) => match[1])).toEqual(['--spaceMD']);
      expect(scssDeclarations(':root { --spaceMd: 8px; }').map((declaration) => declaration.property)).toEqual(['--spaceMd']);
    });

    it('flags Sass variables, interpolation and Sass functions in guarded properties', () => {
      expect(count('$gap: 8px;\n.a { gap: $gap; }')).toBe(1);
      expect(count('.a { padding: page.$main-padding-block 0; }')).toBe(1);
      expect(count('.a { padding-inline-end: calc(#{$size} + 4px); }')).toBe(1);
      expect(count('.a { color: colors.$standartWhiteColor; }')).toBe(1);
    });

    it('allows tokens, keywords, zero, percentages and calc made of tokens', () => {
      expect(count('.a { margin: 0 auto; padding: 0px; gap: var(--spaceMd); }')).toBe(0);
      expect(count('.a { margin: calc(-1 * var(--spaceXl)) 0; }')).toBe(0);
      expect(count('.a { border: var(--borderWidthThin) solid var(--cardBorderColor); border-radius: 50%; }')).toBe(0);
      expect(count('.a { border: none; outline: var(--focusRingWidth) solid var(--colorFocus); }')).toBe(0);
      expect(count('.a { color: currentColor; background: transparent; fill: inherit; }')).toBe(0);
      expect(count('.a { letter-spacing: var(--letterSpacingCode); stroke-width: 2; text-shadow: none; }')).toBe(0);
      expect(count('.a { box-shadow: 0 0 0 var(--borderWidthThick) color-mix(in srgb, var(--colorFocus) 30%, transparent); }')).toBe(0);
    });

    it('leaves layout, custom properties without literals, Sass definitions, media queries and comments alone', () => {
      expect(count('.a { width: 34px; height: 2rem; top: -4px; min-height: 1.5em; flex: 0 0 120px; }')).toBe(0);
      expect(count('.a { --local: var(--spaceMd); --columns: repeat(3, 1fr); --none: 0px; }\n$size: 44px;')).toBe(0);
      expect(count('@media (max-width: 600px) { .a { display: none; } }')).toBe(0);
      expect(count('// margin: 4px;\n/* padding: 8px; */\n.a { display: block; }')).toBe(0);
      expect(count('.a { background-image: url(//cdn.example/x.png); margin: 4px; }')).toBe(1);
      expect(count('.a { font: inherit; caret-color: var(--x); }')).toBe(0);
      expect(count('.a { font: 600 13px Roboto; }')).toBe(1);
    });

    it('applies a named exception only to its exact declaration', () => {
      expect(scssViolations('.a { fill: #ffffff; }', ['fill: #ffffff'])).toEqual([]);
      expect(scssViolations('.a { fill: #fff; }', ['fill: #ffffff'])).toHaveLength(1);
    });

    it('flags inline styles in templates and components', () => {
      expect(htmlStyleViolations('<div style="color: red"></div>')).toHaveLength(1);
      expect(htmlStyleViolations('<div [ngStyle]="s"></div><div [style]="s"></div>')).toHaveLength(2);
      expect(htmlStyleViolations('<div [attr.style]="s"></div><style>.a {}</style>')).toHaveLength(2);
      expect(htmlStyleViolations('<div [style.width.px]="w"></div>')).toHaveLength(1);
      expect(htmlStyleViolations('<div [style.width.px]="w"></div>', ['[style.width.px]'])).toEqual([]);
      expect(htmlStyleViolations('<div class="x" [class.on]="on"></div>')).toEqual([]);
      expect(htmlStyleViolations('<!-- <div style="color: red"></div> -->')).toEqual([]);
      expect(tsStyleViolations('@Component({ styles: `:host { display: block; }` })')).toHaveLength(1);
      expect(tsStyleViolations("@Component({ host: { '[style.color]': 'c' } })")).toHaveLength(1);
      expect(tsStyleViolations('@Component({ template: `<svg [style.color]="color()"></svg>` })')).toHaveLength(1);
      expect(tsStyleViolations("@Component({ styleUrl: './x.scss', host: { '[class.on]': 'on' } })")).toEqual([]);
      expect(tsStyleViolations("const style = 'x';")).toEqual([]);
      expect(tsStyleViolations("const theme = { styles: ['a'] };")).toEqual([]);
    });
  });

  it('scans the stylesheets, templates and components under src but not the token definitions', () => {
    expect(files).toContain('src/styles.scss');
    expect(files).toContain('src/assets/standard-styles/standard-icon-command.scss');
    expect(files).toContain('src/app/app.component.ts');
    for (const definition of TOKEN_DEFINITION_FILES) {
      expect(existsSync(join(UI_ROOT, definition)), definition).toBe(true);
      expect(files).not.toContain(definition);
    }
  });

  it('uses every named exception exactly once, so none outlives its declaration or covers a second one', () => {
    for (const exception of NAMED_STYLE_EXCEPTIONS) {
      const uses = scssDeclarations(source(exception.file)).filter(
        (declaration) => `${declaration.property}: ${declaration.value}` === exception.declaration,
      );

      expect(uses, `${exception.file}: ${exception.declaration}`).toHaveLength(1);
    }
  });

  it('uses every permitted style binding exactly once', () => {
    for (const permitted of PERMITTED_STYLE_BINDINGS) {
      expect(source(permitted.file).split(permitted.binding).length - 1, `${permitted.file}: ${permitted.binding}`).toBe(1);
    }
  });

  it('refers only to spacing, radius, border, focus, shadow, font size and letter spacing tokens that the token files define', () => {
    const defined = new Set(TOKEN_FILES.flatMap((file) => scssDeclarations(source(file)).map((declaration) => declaration.property)));
    const unknown = files
      .filter((file) => file.endsWith('.scss'))
      .flatMap((file) => [...source(file).matchAll(TOKEN_REFERENCE)].map((match) => `${file}: ${match[1]}`))
      .filter((reference) => !defined.has(reference.slice(reference.indexOf(': ') + 2)));

    expect(unknown, 'A misspelt token makes the declaration invalid and the browser drops it silently.').toEqual([]);
  });

  it('keeps the migrated files free of literal look values', () => {
    const counts = scanStyleTokenViolations(UI_ROOT);

    for (const file of MIGRATED_FILES) {
      expect(existsSync(join(UI_ROOT, file)), file).toBe(true);
      expect(counts[file], `${file}\n${RULE}`).toBeUndefined();
    }
  });

  it('matches the shrink-only allowlist exactly: no new file, no higher count, and every lower count is written down', () => {
    const counts = scanStyleTokenViolations(UI_ROOT);
    const keys = [...new Set([...Object.keys(counts), ...Object.keys(STYLE_TOKEN_ALLOWLIST)])].sort();
    const changes = keys
      .filter((file) => counts[file] !== STYLE_TOKEN_ALLOWLIST[file])
      .map((file) => `  ${file}: allowlist ${STYLE_TOKEN_ALLOWLIST[file] ?? 'none'}, found ${counts[file] ?? 0}`);

    expect(changes, `${RULE}\n${changes.join('\n')}`).toEqual([]);
  });
});
