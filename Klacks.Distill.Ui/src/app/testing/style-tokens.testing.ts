// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Scanner behind the style-tokens guard: finds every place where a look value (spacing, corner radius, border width, outline,
 * shadow, font size, letter spacing, stroke width, colour) is written as a literal instead of a token, and every inline style
 * in a template or component.
 * Counting unit is one declaration (scss), one style attribute or binding (html and inline templates) and one inline styles
 * block or host style binding (ts). Used by style-tokens-only.guard.spec.ts; the rule and the token scale are in docs/style-tokens.md.
 * A local custom property that holds a literal length or colour counts too, so a token cannot be bypassed through it.
 * Known limits: a Sass variable is counted where a guarded property uses it, not where it is defined; literals passed as mixin
 * arguments, static host style attributes and SVG presentation attributes are not seen.
 */
import { readFileSync } from 'fs';
import { join, relative } from 'path';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './source-files.testing';

const STYLE_SCANNED_ROOT = 'src';
const TEST_SUPPORT_FOLDER = 'src/app/testing/';
const STYLESHEET_EXTENSION = '.scss';
const TEMPLATE_EXTENSION = '.html';
const SCRIPT_EXTENSION = '.ts';
const EXCLUDED_SCRIPT_SUFFIXES: readonly string[] = ['.spec.ts', '.d.ts'];
export const TOKEN_DEFINITION_FILES: readonly string[] = [
  'src/assets/standard-styles/standard-tokens.scss',
  'src/assets/standard-styles/typography.scss',
  'src/assets/standard-styles/color-themes.scss',
  'src/assets/standard-styles/colors.scss',
];

export interface NamedStyleException {
  readonly file: string;
  readonly declaration: string;
  readonly reason: string;
}

const QR_REASON = 'a QR code must be black on white in every theme, or phones cannot read it';
const CROP_REASON = 'the crop viewport is sized at runtime from the picture';

export const NAMED_STYLE_EXCEPTIONS: readonly NamedStyleException[] = [
  { file: 'src/app/presentation/shared/qr-code/qr-code.component.scss', declaration: 'fill: #ffffff', reason: QR_REASON },
  { file: 'src/app/presentation/shared/qr-code/qr-code.component.scss', declaration: 'fill: #000000', reason: QR_REASON },
  {
    file: 'src/styles.scss',
    declaration: 'margin: -1px',
    reason: 'the visually hidden .sr-only pattern; it hides an element, it is not a look',
  },
];

export interface PermittedStyleBinding {
  readonly file: string;
  readonly binding: string;
  readonly reason: string;
}

export const PERMITTED_STYLE_BINDINGS: readonly PermittedStyleBinding[] = [
  {
    file: 'src/app/presentation/workplace/dashboard/dashboard.component.html',
    binding: '[style.flex-grow]',
    reason: 'the share of a progress bar part is data, not a look',
  },
  {
    file: 'src/app/presentation/workplace/profile/profile-picture-crop-dialog/profile-picture-crop-dialog.component.html',
    binding: '[style.width.px]',
    reason: CROP_REASON,
  },
  {
    file: 'src/app/presentation/workplace/profile/profile-picture-crop-dialog/profile-picture-crop-dialog.component.html',
    binding: '[style.height.px]',
    reason: CROP_REASON,
  },
];

const SIDE = '(?:-(?:top|right|bottom|left|inline|block)(?:-(?:start|end))?)?';
const GUARDED_PROPERTY = new RegExp(
  '^(?:' +
    [
      '(?:margin|padding)(?:-[a-z-]+)?',
      '(?:row-|column-)?gap',
      'border(?:-[a-z]+)*-radius',
      `border${SIDE}(?:-width|-color)?`,
      'outline(?:-(?:width|offset|color))?',
      '(?:box|text)-shadow',
      'font(?:-size)?',
      '(?:caret-|accent-|text-decoration-)?color',
      'background(?:-color)?',
      'fill',
      'stroke(?:-width)?',
      'letter-spacing',
    ].join('|') +
    ')$',
);
const ALLOWED_WORDS = new Set([
  'none',
  'auto',
  'inherit',
  'initial',
  'unset',
  'revert',
  'currentcolor',
  'transparent',
  'solid',
  'dashed',
  'dotted',
  'double',
  'hidden',
  'inset',
  'important',
  'var',
  'calc',
  'min',
  'max',
  'clamp',
  'color-mix',
  'in',
  'srgb',
  'oklab',
]);
const LENGTH_WITH_UNIT = /(?<![\w-])-?(?:\d+\.?\d*|\.\d+)[a-z]+\b/gi;
const ZERO_LENGTH = /^-?0+(?:\.0+)?[a-z]+$/i;
const HEX_COLOUR = /#[0-9a-f]{3,8}\b/i;
const SASS_VALUE = /\$|#\{/;
const CUSTOM_PROPERTY_NAME = /var\(\s*--[\w-]+/g;
const WORD = /[a-z][a-z-]*/gi;
const NUMBER_WITH_UNIT = /(?<![\w-])-?(?:\d+\.?\d*|\.\d+)[a-z%]*/gi;
const BLOCK_COMMENT = /\/\*[\s\S]*?\*\//g;
const LINE_COMMENT = /(^|\s)\/\/.*$/gm;
const HTML_COMMENT = /<!--[\s\S]*?-->/g;
const INTERPOLATION = /#\{[^}]*\}/g;
const DECLARATION = /^\s*(--[\w-]+|[a-z][a-z-]*)\s*:\s*([\s\S]+?)\s*$/;
const CUSTOM_PROPERTY_PREFIX = '--';
const LITERAL_IN_CUSTOM_PROPERTY = /\$|#\{|#[0-9a-f]{3,8}\b|\b(?:rgba?|hsla?)\(|(?<![\w-])-?(?:\d*\.)?[1-9]\d*(?:px|rem|em|pt)\b/i;
const WHITESPACE_RUN = /\s+/g;
const STYLE_ATTRIBUTE = /\sstyle\s*=/gi;
const NG_STYLE_BINDING = /\[(?:ngStyle|style|attr\.style)\]\s*=|<style\b/g;
const STYLE_PROPERTY_BINDING = /\[style\.[\w.-]+\]/g;
const INLINE_TEMPLATE = /\btemplate\s*:\s*`([^`]*)`/g;
const INLINE_STYLES_BLOCK = /\bstyles\s*:\s*[`'"[]/g;
const COMPONENT_DECORATOR = '@Component(';
const HOST_STYLE_BINDING = /['"]\[style(?:\.[\w.-]+)?\]['"]\s*:|@HostBinding\(\s*['"]style\b/g;

export interface ScssDeclaration {
  readonly property: string;
  readonly value: string;
}

const toPosix = (value: string): string => value.split('\\').join('/');

export function scssDeclarations(source: string): ScssDeclaration[] {
  const cleaned = source.replace(BLOCK_COMMENT, '').replace(LINE_COMMENT, '$1').replace(INTERPOLATION, '$interpolation');
  const declarations: ScssDeclaration[] = [];
  let segment = '';
  for (const character of cleaned) {
    if (character === '{') {
      segment = '';
    } else if (character === ';' || character === '}') {
      const match = segment.match(DECLARATION);
      if (match) declarations.push({ property: match[1].startsWith(CUSTOM_PROPERTY_PREFIX) ? match[1] : match[1].toLowerCase(), value: match[2].replace(WHITESPACE_RUN, ' ') });
      segment = '';
    } else {
      segment += character;
    }
  }
  return declarations;
}

function isLiteralLookValue(value: string): boolean {
  if (SASS_VALUE.test(value) || HEX_COLOUR.test(value)) return true;
  const lengths = value.match(LENGTH_WITH_UNIT) ?? [];
  if (lengths.some((length) => !ZERO_LENGTH.test(length))) return true;
  const words = value.replace(CUSTOM_PROPERTY_NAME, 'var(').replace(NUMBER_WITH_UNIT, '').match(WORD) ?? [];
  return words.some((word) => !ALLOWED_WORDS.has(word.toLowerCase()));
}

export function scssViolations(source: string, exempt: readonly string[] = []): ScssDeclaration[] {
  return scssDeclarations(source).filter(
    (declaration) =>
      (declaration.property.startsWith(CUSTOM_PROPERTY_PREFIX)
        ? LITERAL_IN_CUSTOM_PROPERTY.test(declaration.value)
        : GUARDED_PROPERTY.test(declaration.property) && isLiteralLookValue(declaration.value)) &&
      !exempt.includes(`${declaration.property}: ${declaration.value}`),
  );
}

export function htmlStyleViolations(template: string, permitted: readonly string[] = []): string[] {
  const source = template.replace(HTML_COMMENT, '');
  const bindings = (source.match(STYLE_PROPERTY_BINDING) ?? []).filter((binding) => !permitted.includes(binding));
  return [...(source.match(STYLE_ATTRIBUTE) ?? []), ...(source.match(NG_STYLE_BINDING) ?? []), ...bindings];
}

export function tsStyleViolations(source: string): string[] {
  const templates = [...source.matchAll(INLINE_TEMPLATE)].flatMap((match) => htmlStyleViolations(match[1]));
  const inlineStyles = source.includes(COMPONENT_DECORATOR) ? (source.match(INLINE_STYLES_BLOCK) ?? []) : [];
  return [...inlineStyles, ...(source.match(HOST_STYLE_BINDING) ?? []), ...templates];
}

const isScannedFile = (path: string): boolean => {
  const lower = path.toLowerCase();
  if (lower.endsWith(STYLESHEET_EXTENSION) || lower.endsWith(TEMPLATE_EXTENSION)) return true;
  return lower.endsWith(SCRIPT_EXTENSION) && !EXCLUDED_SCRIPT_SUFFIXES.some((suffix) => lower.endsWith(suffix));
};

function violationCount(file: string, source: string): number {
  if (file.endsWith(STYLESHEET_EXTENSION)) {
    const exempt = NAMED_STYLE_EXCEPTIONS.filter((exception) => exception.file === file).map((exception) => exception.declaration);
    return scssViolations(source, exempt).length;
  }
  if (file.endsWith(TEMPLATE_EXTENSION)) {
    const permitted = PERMITTED_STYLE_BINDINGS.filter((binding) => binding.file === file).map((binding) => binding.binding);
    return htmlStyleViolations(source, permitted).length;
  }
  return tsStyleViolations(source).length;
}

/**
 * Lists the scanned files: stylesheets, templates and production scripts under src, without the testing folder and the token files.
 * @param uiRoot - Absolute path of the Klacks.Distill.Ui project root; returned paths are relative to it in posix form
 */
export function scanStyleTokenFiles(uiRoot: string): string[] {
  return collectFiles(join(uiRoot, STYLE_SCANNED_ROOT), isScannedFile, BUILD_OUTPUT_FOLDERS)
    .map((path) => toPosix(relative(uiRoot, path)))
    .filter((file) => !file.startsWith(TEST_SUPPORT_FOLDER) && !TOKEN_DEFINITION_FILES.includes(file))
    .sort();
}

/**
 * Counts the violations per scanned file and returns only the files that have any.
 * @param uiRoot - Absolute path of the Klacks.Distill.Ui project root; keys are relative to it in posix form
 */
export function scanStyleTokenViolations(uiRoot: string): Record<string, number> {
  const counts: Record<string, number> = {};
  for (const file of scanStyleTokenFiles(uiRoot)) {
    const count = violationCount(file, readFileSync(join(uiRoot, file), 'utf8'));
    if (count > 0) counts[file] = count;
  }
  return counts;
}
