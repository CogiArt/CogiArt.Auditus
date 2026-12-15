// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// The trusted script that runs in every fresh engine before the plugin is loaded. It removes what a plugin does not need and what
/// could allocate or recurse outside Jint's limits (binary buffers, typed arrays, atomics, proxies, weak references), and replaces the
/// built-ins that build one large string or walk nested arrays in a single native call (<c>repeat</c>, <c>padStart</c>,
/// <c>padEnd</c>, <c>join</c>, which <c>toString</c> uses, and <c>flat</c>) with script versions, so their work is counted step by step and their
/// recursion is script recursion under the recursion limit. The replacements cannot be replaced or removed by the plugin.
/// The placeholder <c>__MAX__</c> is the longest string these may build.
/// </summary>
internal static class PluginScriptPrelude
{
    internal const string MaxPlaceholder = "__MAX__";

    internal const string Source = """
        (function () {
          'use strict';
          const g = globalThis;
          ['ArrayBuffer', 'SharedArrayBuffer', 'DataView', 'Atomics', 'Proxy', 'WeakRef', 'FinalizationRegistry',
           'Int8Array', 'Uint8Array', 'Uint8ClampedArray', 'Int16Array', 'Uint16Array', 'Int32Array', 'Uint32Array',
           'Float16Array', 'Float32Array', 'Float64Array', 'BigInt64Array', 'BigUint64Array'].forEach(function (name) { delete g[name]; });
          const max = __MAX__;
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
        })();
        """;
}
