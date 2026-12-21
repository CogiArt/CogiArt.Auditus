// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The trusted script that runs in every fresh engine before the plugin is loaded. It removes what a plugin does not need and what
/// could allocate or recurse outside Jint's limits (binary buffers, typed arrays, atomics, proxies, weak references), and replaces the
/// built-ins that build one large string, a long array or walk nested arrays in a single native call: <c>join</c> (which
/// <c>toString</c> uses), <c>toLocaleString</c>, <c>flat</c> and <c>String.raw</c> become script versions, so their work is counted step by step and their
/// recursion is script recursion under the recursion limit; <c>repeat</c>, <c>padStart</c>, <c>padEnd</c> and <c>concat</c> check the
/// length first; <c>replace</c>, <c>replaceAll</c> and the regular expression's replace get a counting replacement function (the
/// <c>$</c> patterns are expanded in script); <c>split</c> is capped by its limit; <c>Object.keys</c>, <c>values</c>, <c>entries</c>, <c>getOwnPropertyNames</c>,
/// <c>getOwnPropertyDescriptors</c>, <c>assign</c> and <c>Reflect.ownKeys</c> refuse a string longer than <c>__MAXITEMS__</c>, which they
/// would turn into one property per character; <c>match</c>, <c>matchAll</c> (also the regular expression's), <c>normalize</c>, the
/// case conversions, <c>encodeURI</c>, <c>encodeURIComponent</c> and <c>escape</c>, whose result can be many times their input,
/// refuse an input longer than <c>__MAX__</c>; <c>JSON.stringify</c> runs with a counting
/// replacer that applies the caller's replacer and estimates the output size. The replacements cannot be replaced or removed by the
/// plugin. The placeholder <c>__MAX__</c> is the longest string these may build, <c>__MAXITEMS__</c> the most parts of a split.
/// </summary>
internal static class PluginScriptPrelude
{
    internal const string MaxPlaceholder = "__MAX__";

    internal const string MaxItemsPlaceholder = "__MAXITEMS__";

    internal const string Source = """
        (function () {
          'use strict';
          const g = globalThis;
          ['ArrayBuffer', 'SharedArrayBuffer', 'DataView', 'Atomics', 'Proxy', 'ShadowRealm', 'WeakRef', 'FinalizationRegistry',
           'Int8Array', 'Uint8Array', 'Uint8ClampedArray', 'Int16Array', 'Uint16Array', 'Int32Array', 'Uint32Array',
           'Float16Array', 'Float32Array', 'Float64Array', 'BigInt64Array', 'BigUint64Array'].forEach(function (name) { delete g[name]; });
          const max = __MAX__;
          const maxItems = __MAXITEMS__;
          const maxGap = 10;
          const escapeWidth = 6;
          const valueWidth = 24;
          const punctuationWidth = 4;
          const tooLong = function () { throw new RangeError('The string would be too long.'); };
          const repeat = String.prototype.repeat;
          const padStart = String.prototype.padStart;
          const padEnd = String.prototype.padEnd;
          const lock = function (target, name, fn) {
            Object.defineProperty(target, name, { value: fn, writable: false, configurable: false, enumerable: false });
          };
          lock(String.prototype, 'repeat', function (count) {
            const text = String(this);
            if (text.length * Number(count) > max) { tooLong(); }
            return repeat.call(text, count);
          });
          lock(String.prototype, 'padStart', function (length, fill) {
            if (Number(length) > max) { tooLong(); }
            return padStart.call(this, length, fill);
          });
          lock(String.prototype, 'padEnd', function (length, fill) {
            if (Number(length) > max) { tooLong(); }
            return padEnd.call(this, length, fill);
          });
          lock(Array.prototype, 'join', function (separator) {
            const list = Object(this);
            const length = list.length >>> 0;
            const glue = separator === undefined ? ',' : String(separator);
            let result = '';
            for (let index = 0; index < length; index++) {
              if (index > 0) { result += glue; }
              const item = list[index];
              if (item !== undefined && item !== null) { result += String(item); }
              if (result.length > max) { tooLong(); }
            }
            return result;
          });
          lock(Array.prototype, 'toLocaleString', function () {
            const list = Object(this);
            const length = list.length >>> 0;
            let result = '';
            for (let index = 0; index < length; index++) {
              if (index > 0) { result += ','; }
              const item = list[index];
              if (item !== undefined && item !== null) { result += String(item.toLocaleString()); }
              if (result.length > max) { tooLong(); }
            }
            return result;
          });
          const shortInput = function (fn) {
            return function () {
              if (String(this).length > max) { tooLong(); }
              return fn.apply(this, arguments);
            };
          };
          ['match', 'matchAll', 'normalize', 'toUpperCase', 'toLowerCase', 'toLocaleUpperCase', 'toLocaleLowerCase'].forEach(function (name) {
            lock(String.prototype, name, shortInput(String.prototype[name]));
          });
          [Symbol.match, Symbol.matchAll].forEach(function (symbol) {
            const native = RegExp.prototype[symbol];
            lock(RegExp.prototype, symbol, function (text) {
              if (String(text).length > max) { tooLong(); }
              return native.call(this, text);
            });
          });
          ['encodeURI', 'encodeURIComponent', 'escape'].forEach(function (name) {
            const native = g[name];
            lock(g, name, function (text) {
              if (String(text).length > max) { tooLong(); }
              return native(text);
            });
          });
          const flatInto = function (target, source, depth) {
            for (let index = 0; index < source.length; index++) {
              if (!(index in source)) { continue; }
              const item = source[index];
              if (depth > 0 && Array.isArray(item)) { flatInto(target, item, depth - 1); } else { target.push(item); }
            }
            return target;
          };
          lock(Array.prototype, 'flat', function (depth) {
            return flatInto([], Object(this), depth === undefined ? 1 : Math.floor(Number(depth)) || 0);
          });
          const substitute = function (template, args, budget) {
            const named = typeof args[args.length - 1] !== 'string';
            const groups = named ? args[args.length - 1] : undefined;
            const whole = args[args.length - (named ? 2 : 1)];
            const position = args[args.length - (named ? 3 : 2)];
            const captures = Array.prototype.slice.call(args, 1, args.length - (named ? 3 : 2));
            const match = String(args[0]);
            const capture = function (number) {
              const value = captures[number - 1];
              return value === undefined ? '' : String(value);
            };
            let out = '';
            for (let index = 0; index < template.length; index++) {
              const next = template[index + 1];
              if (template[index] !== '$' || next === undefined) {
                out += template[index];
              } else if (next === '$') {
                out += '$'; index++;
              } else if (next === '&') {
                out += match; index++;
              } else if (next === '`') {
                out += whole.slice(0, position); index++;
              } else if (next === "'") {
                out += whole.slice(position + match.length); index++;
              } else if (next >= '0' && next <= '9') {
                const second = index + 1 + 1;
                const two = Number(template.slice(index + 1, second + 1));
                const one = Number(next);
                if (template.length > second && template[second] >= '0' && template[second] <= '9' && two >= 1 && two <= captures.length) {
                  out += capture(two); index = second;
                } else if (one >= 1 && one <= captures.length) {
                  out += capture(one); index++;
                } else {
                  out += '$';
                }
              } else if (next === '<' && groups !== undefined && template.indexOf('>', index + 1 + 1) >= 0) {
                const close = template.indexOf('>', index + 1 + 1);
                const value = groups[template.slice(index + 2, close)];
                out += value === undefined ? '' : String(value);
                index = close;
              } else {
                out += '$';
              }
              if (out.length > budget) { tooLong(); }
            }
            return out;
          };
          const boundedReplace = function (native) {
            return function (pattern, replacement) {
              const text = String(this);
              let budget = max - text.length;
              const user = typeof replacement === 'function' ? replacement : undefined;
              const template = user === undefined ? String(replacement) : '';
              const produce = function () {
                const value = user !== undefined ? String(user.apply(undefined, arguments)) : substitute(template, arguments, budget);
                budget -= value.length;
                if (budget < 0) { tooLong(); }
                return value;
              };
              return native.call(this, pattern, produce);
            };
          };
          lock(String.prototype, 'replace', boundedReplace(String.prototype.replace));
          lock(String.prototype, 'replaceAll', boundedReplace(String.prototype.replaceAll));
          lock(RegExp.prototype, Symbol.replace, boundedReplace(RegExp.prototype[Symbol.replace]));
          const boundedSplit = function (native) {
            return function (separator, limit) {
              const cap = limit === undefined ? maxItems + 1 : Math.min(limit >>> 0, maxItems + 1);
              const parts = native.call(this, separator, cap);
              if (parts.length > maxItems) { tooLong(); }
              return parts;
            };
          };
          lock(String.prototype, 'split', boundedSplit(String.prototype.split));
          lock(RegExp.prototype, Symbol.split, boundedSplit(RegExp.prototype[Symbol.split]));
          const concat = String.prototype.concat;
          lock(String.prototype, 'concat', function () {
            const parts = [];
            let length = String(this).length;
            for (let index = 0; index < arguments.length; index++) {
              parts.push(String(arguments[index]));
              length += parts[index].length;
              if (length > max) { tooLong(); }
            }
            return concat.apply(String(this), parts);
          });
          lock(String, 'raw', function (strings) {
            const raw = Object(Object(strings).raw);
            const length = raw.length >>> 0;
            let out = '';
            for (let index = 0; index < length; index++) {
              out += String(raw[index]);
              if (index + 1 < length && index + 1 < arguments.length) { out += String(arguments[index + 1]); }
              if (out.length > max) { tooLong(); }
            }
            return out;
          });
          const stringValueOf = String.prototype.valueOf;
          const checkKeyed = function (value) {
            let length = typeof value === 'string' ? value.length : -1;
            if (length < 0 && value !== null && typeof value === 'object') {
              try { length = stringValueOf.call(value).length; } catch (error) { length = -1; }
            }
            if (length > maxItems) { tooLong(); }
          };
          ['keys', 'values', 'entries', 'getOwnPropertyNames', 'getOwnPropertyDescriptors'].forEach(function (name) {
            const native = Object[name];
            lock(Object, name, function (target) {
              checkKeyed(target);
              return native.call(Object, target);
            });
          });
          const assign = Object.assign;
          lock(Object, 'assign', function (target) {
            for (let index = 1; index < arguments.length; index++) { checkKeyed(arguments[index]); }
            return assign.apply(Object, arguments);
          });
          const ownKeys = Reflect.ownKeys;
          lock(Reflect, 'ownKeys', function (target) {
            checkKeyed(target);
            return ownKeys.call(Reflect, target);
          });
          const stringify = JSON.stringify;
          lock(JSON, 'stringify', function (value, replacer, space) {
            const indent = space instanceof Number ? Number(space) : space instanceof String ? String(space) : space;
            const gap = typeof indent === 'number' ? Math.min(maxGap, Math.max(0, Math.floor(indent) || 0))
              : typeof indent === 'string' ? Math.min(maxGap, indent.length) : 0;
            const user = typeof replacer === 'function' ? replacer : undefined;
            let allowed;
            if (Array.isArray(replacer)) {
              allowed = new Set();
              for (let index = 0; index < replacer.length; index++) {
                const key = replacer[index];
                if (typeof key === 'string' || typeof key === 'number' || key instanceof String || key instanceof Number) { allowed.add(String(key)); }
              }
            }
            const depths = new Map();
            let size = 0;
            let root = true;
            const counted = function (key, item) {
              if (root) {
                root = false;
              } else if (allowed !== undefined && !Array.isArray(this) && !allowed.has(key)) {
                return undefined;
              }
              const result = user !== undefined ? user.call(this, key, item) : item;
              const depth = (depths.get(this) || 0) + 1;
              if (result !== null && typeof result === 'object') { depths.set(result, depth); }
              size += key.length * escapeWidth + depth * gap + (typeof result === 'string' ? result.length * escapeWidth : valueWidth) + punctuationWidth;
              if (size > max) { tooLong(); }
              return result;
            };
            return stringify.call(JSON, value, counted, indent);
          });
        })();
        """;
}
