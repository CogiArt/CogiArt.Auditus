// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChatMarkdownBlock } from '../models/assistant/chat-markdown-block.interface';
import { ChatMarkdownRun } from '../models/assistant/chat-markdown-run.interface';
import { parseChatMarkdown } from './chat-markdown.helper';

const plain = (text: string): ChatMarkdownRun => ({ text, bold: false, italic: false, code: false });
const bold = (text: string): ChatMarkdownRun => ({ text, bold: true, italic: false, code: false });
const italic = (text: string): ChatMarkdownRun => ({ text, bold: false, italic: true, code: false });
const code = (text: string): ChatMarkdownRun => ({ text, bold: false, italic: false, code: true });
const paragraph = (...runs: ChatMarkdownRun[]): ChatMarkdownBlock => ({ kind: 'paragraph', items: [runs], start: 1 });
const textOf = (blocks: readonly ChatMarkdownBlock[]): string =>
  blocks.map((block) => block.items.map((item) => item.map((run) => run.text).join('')).join('|')).join('/');

describe('parseChatMarkdown', () => {
  it('gives no block for an empty or blank text', () => {
    expect(parseChatMarkdown('')).toEqual([]);
    expect(parseChatMarkdown(' \n\n ')).toEqual([]);
  });

  it('keeps a text without markers as one plain paragraph', () => {
    expect(parseChatMarkdown('You have 12 notes.')).toEqual([paragraph(plain('You have 12 notes.'))]);
  });

  it('cuts paragraphs at blank lines and keeps a single line break inside a paragraph', () => {
    expect(parseChatMarkdown('One\ntwo\n\n\nThree\r\n\r\nFour')).toEqual([paragraph(plain('One\ntwo')), paragraph(plain('Three')), paragraph(plain('Four'))]);
  });

  it('shows bold, italic and inline code without their markers', () => {
    expect(parseChatMarkdown('**Auditus makes** notes, *short* ones with `code`.')).toEqual([
      paragraph(bold('Auditus makes'), plain(' notes, '), italic('short'), plain(' ones with '), code('code'), plain('.')),
    ]);
  });

  it('nests bold inside italic and keeps markers inside code literal', () => {
    expect(parseChatMarkdown('*a **b** c*')).toEqual([
      paragraph(italic('a '), { text: 'b', bold: true, italic: true, code: false }, italic(' c')),
    ]);
    expect(parseChatMarkdown('`**x**`')).toEqual([paragraph(code('**x**'))]);
  });

  it('shows bold italic between three stars', () => {
    expect(parseChatMarkdown('a ***b c*** d')).toEqual([paragraph(plain('a '), { text: 'b c', bold: true, italic: true, code: false }, plain(' d'))]);
  });

  it('keeps unclosed and empty markers as text', () => {
    expect(parseChatMarkdown('**Auditus macht')).toEqual([paragraph(plain('**Auditus macht'))]);
    expect(parseChatMarkdown('a ** b')).toEqual([paragraph(plain('a ** b'))]);
    expect(parseChatMarkdown('2 * 3 * 4')).toEqual([paragraph(plain('2 * 3 * 4'))]);
    expect(parseChatMarkdown('a ****')).toEqual([paragraph(plain('a ****'))]);
    expect(parseChatMarkdown('`open')).toEqual([paragraph(plain('`open'))]);
    expect(parseChatMarkdown('snake_case_name and __x__')).toEqual([paragraph(plain('snake_case_name and __x__'))]);
  });

  it('does not carry bold over a blank line', () => {
    expect(parseChatMarkdown('**a\n\nb**')).toEqual([paragraph(plain('**a')), paragraph(plain('b**'))]);
  });

  it('makes a bulleted list of lines starting with -, * or +, also without a blank line before it', () => {
    expect(parseChatMarkdown('Your notes:\n- **Anna** wrote\n* Ben called\n+ Carla')).toEqual([
      paragraph(plain('Your notes:')),
      { kind: 'bullets', items: [[bold('Anna'), plain(' wrote')], [plain('Ben called')], [plain('Carla')]], start: 1 },
    ]);
  });

  it('makes a numbered list that keeps its first number', () => {
    expect(parseChatMarkdown('3. three\n4) four\n9. nine')).toEqual([
      { kind: 'numbers', items: [[plain('three')], [plain('four')], [plain('nine')]], start: 3 },
    ]);
  });

  it('flattens indented sub-items into the list and joins an indented continuation line to its item', () => {
    expect(parseChatMarkdown('- a\n  - b\n  more of b\n- c')).toEqual([
      { kind: 'bullets', items: [[plain('a')], [plain('b\nmore of b')], [plain('c')]], start: 1 },
    ]);
  });

  it('gives a nested list of the other kind a block of its own and keeps the numbering', () => {
    expect(parseChatMarkdown('1. a\n   - b\n2. c')).toEqual([
      { kind: 'numbers', items: [[plain('a')]], start: 1 },
      { kind: 'bullets', items: [[plain('b')]], start: 1 },
      { kind: 'numbers', items: [[plain('c')]], start: 2 },
    ]);
  });

  it('ends a list at a line without marker and at a change of list kind', () => {
    expect(parseChatMarkdown('- a\nAfter\n1. one\n- b')).toEqual([
      { kind: 'bullets', items: [[plain('a')]], start: 1 },
      paragraph(plain('After')),
      { kind: 'numbers', items: [[plain('one')]], start: 1 },
      { kind: 'bullets', items: [[plain('b')]], start: 1 },
    ]);
  });

  it('shows a heading as a block of its own without the hashes', () => {
    expect(parseChatMarkdown('## Today\nText')).toEqual([{ kind: 'heading', items: [[plain('Today')]], start: 1 }, paragraph(plain('Text'))]);
    expect(parseChatMarkdown('#hashtag')).toEqual([paragraph(plain('#hashtag'))]);
  });

  it('keeps a code block literal, also while its fence is still open', () => {
    expect(parseChatMarkdown('```js\nconst a = **1**;\n<b>x</b>\n```\nAfter')).toEqual([
      { kind: 'code', items: [[code('const a = **1**;\n<b>x</b>')]], start: 1 },
      paragraph(plain('After')),
    ]);
    expect(parseChatMarkdown('```\nhalf')).toEqual([{ kind: 'code', items: [[code('half')]], start: 1 }]);
  });

  it('drops horizontal rules and quote markers', () => {
    expect(parseChatMarkdown('a\n---\n> quoted\n***')).toEqual([paragraph(plain('a')), paragraph(plain('quoted'))]);
  });

  it('shows only the text of a link and the alt text of an image, never their address', () => {
    expect(parseChatMarkdown('See [the **guide**](javascript:alert(1)) and ![logo](https://x.test/a.png).')).toEqual([
      paragraph(plain('See the '), bold('guide'), plain(' and logo.')),
    ]);
    expect(parseChatMarkdown('[a](b c) [x] [](y)')).toEqual([paragraph(plain('[a](b c) [x] [](y)'))]);
    expect(parseChatMarkdown('[a](b(c)) and [d](e(f)')).toEqual([paragraph(plain('a and [d](e(f)'))]);
  });

  it('keeps HTML as literal text', () => {
    const html = '<script>alert(1)</script><img src=x onerror=alert(2)><a href="javascript:x">y</a>';
    expect(parseChatMarkdown(html)).toEqual([paragraph(plain(html))]);
    expect(parseChatMarkdown('**<img src=x onerror=alert(1)>**')).toEqual([paragraph(bold('<img src=x onerror=alert(1)>'))]);
  });

  it('never loses or adds a character of a chunk of a streamed answer except the markers', () => {
    const answer = '**Auditus macht** Notizen.\n\n- *eins*\n- `zwei`\n1. drei';
    for (let length = 0; length <= answer.length; length++) {
      expect(() => parseChatMarkdown(answer.slice(0, length))).not.toThrow();
    }
    expect(textOf(parseChatMarkdown('**Auditus ma'))).toBe('**Auditus ma');
    expect(textOf(parseChatMarkdown(answer))).toBe('Auditus macht Notizen./eins|zwei/drei');
  });

  it('parses a long text of unclosed markers and unclosed link addresses in time', () => {
    const noisy = (repeats: number): string => '*a [c **d (x) '.repeat(repeats) + '`';
    const addresses = (repeats: number): string => '[a](x'.repeat(repeats);
    const linearOnly = 3;
    const rounds = 5;
    const timeOf = (text: string): number => {
      const started = performance.now();
      parseChatMarkdown(text);
      return performance.now() - started;
    };
    // Twice the text takes about twice the time when the scan is linear and four times when it is quadratic. The fastest of
    // several alternating rounds leaves out pauses of the machine, and a ratio does not depend on how fast the machine is.
    const growthWhenDoubled = (build: (repeats: number) => string, repeats: number): number => {
      const single = build(repeats);
      const double = build(2 * repeats);
      expect(textOf(parseChatMarkdown(double))).toBe(double.trim());
      const times = Array.from({ length: rounds }, () => [timeOf(single), timeOf(double)]);
      return Math.min(...times.map((time) => time[1])) / Math.min(...times.map((time) => time[0]));
    };

    expect(growthWhenDoubled(noisy, 20000)).toBeLessThan(linearOnly);
    expect(growthWhenDoubled(addresses, 5000)).toBeLessThan(linearOnly);
  }, 120000);
});
