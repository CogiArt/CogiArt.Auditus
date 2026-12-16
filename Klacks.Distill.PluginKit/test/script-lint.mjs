// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Finds the template literals with an expression and the tagged templates in a bundled plugin.js, which the server refuses (scriptInvalid)
 * because it cannot count their memory. A small scanner for comments, strings, regular expressions and templates, good for the formatted output of the
 * kit's build; the server's parser (`distill-plugin validate`) has the last word.
 * @param lintScript - Returns the list of error texts for the text of a plugin.js; an empty list means no template with an expression and no tag
 */

const REGEX_AFTER_CHARACTERS = new Set(['(', ',', '=', ':', '[', '!', '&', '|', '?', '{', '}', ';', '+', '-', '*', '%', '<', '>', '~', '^']);
const REGEX_AFTER_WORDS = new Set(['return', 'typeof', 'case', 'in', 'of', 'delete', 'void', 'throw', 'new', 'else', 'do', 'instanceof', 'yield', 'await']);
const IDENTIFIER_CHARACTER = /[A-Za-z0-9_$]/u;
const ADVICE = 'build plugin.js with the kit (`npm run build` lowers template literals with esbuild: supported: { \'template-literal\': false })';

export const lintScript = (code) => {
  const lines = [];
  let line = 1;
  let last = '';
  let lastWord = '';
  const countLines = (from, to) => {
    for (let index = from; index < to; index += 1) if (code[index] === '\n') line += 1;
  };

  const skipString = (start, quote) => {
    let index = start + 1;
    while (index < code.length && code[index] !== quote) index += code[index] === '\\' ? 2 : 1;
    return index + 1;
  };

  const skipRegex = (start) => {
    let index = start + 1;
    let inClass = false;
    while (index < code.length && (inClass || code[index] !== '/')) {
      if (code[index] === '\\') index += 1;
      else if (code[index] === '[') inClass = true;
      else if (code[index] === ']') inClass = false;
      index += 1;
    }
    return index + 1;
  };

  const scanTemplate = (start) => {
    let index = start + 1;
    while (index < code.length && code[index] !== '`') {
      if (code[index] === '\\') index += 2;
      else if (code[index] === '$' && code[index + 1] === '{') {
        lines.push(line);
        index = scanCode(index + 2, true);
      } else {
        if (code[index] === '\n') line += 1;
        index += 1;
      }
    }
    return index + 1;
  };

  const isTag = () => last === ')' || last === ']' || (last === 'a' && !REGEX_AFTER_WORDS.has(lastWord));

  const isRegexStart = () => last === '' || REGEX_AFTER_CHARACTERS.has(last) || REGEX_AFTER_WORDS.has(lastWord);

  const scanCode = (start, untilBrace) => {
    let depth = 0;
    let index = start;
    while (index < code.length) {
      const character = code[index];
      if (character === '\n') {
        line += 1;
        index += 1;
      } else if (/\s/u.test(character)) {
        index += 1;
      } else if (character === '/' && code[index + 1] === '/') {
        while (index < code.length && code[index] !== '\n') index += 1;
      } else if (character === '/' && code[index + 1] === '*') {
        const end = code.indexOf('*/', index + 2);
        const stop = end < 0 ? code.length : end + 2;
        countLines(index, stop);
        index = stop;
      } else if (character === '"' || character === '\'') {
        index = skipString(index, character);
        last = '"';
        lastWord = '';
      } else if (character === '`') {
        if (isTag()) lines.push(line);
        index = scanTemplate(index);
        last = '`';
        lastWord = '';
      } else if (character === '/' && isRegexStart()) {
        index = skipRegex(index);
        last = '/';
        lastWord = '';
      } else if (IDENTIFIER_CHARACTER.test(character)) {
        let end = index;
        while (end < code.length && IDENTIFIER_CHARACTER.test(code[end])) end += 1;
        lastWord = code.slice(index, end);
        last = 'a';
        index = end;
      } else {
        if (character === '{') depth += 1;
        if (character === '}') {
          if (depth === 0 && untilBrace) return index + 1;
          depth -= 1;
        }
        last = character;
        lastWord = '';
        index += 1;
      }
    }
    return index;
  };

  scanCode(0, false);
  return lines.length === 0
    ? []
    : [`plugin.js holds ${lines.length} template literal(s) with an expression or tagged template(s), the first at line ${lines[0]}; the server refuses it (scriptInvalid). Write them in plugin.ts as you like, but ${ADVICE}`];
};
