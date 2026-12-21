// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Test fixture: breaks one rule of the sandbox, chosen by the setting `mode`, so the kit tests can see that the replay refuses it.
 */
const message = (ctx, extra) => ({
  id: 'm1', kind: 'direct', senderName: 'a', senderAddress: 'a', text: 'x', createdUtc: ctx.nowUtc, isBot: false, ...extra,
});

export function check() {
  return null;
}

export function readOne() {
  return null;
}

export function read(ctx) {
  const mode = ctx.settings.mode;
  if (mode === 'undeclared') ctx.call('nope');
  if (mode === 'badpath') ctx.call('ping', { path: { id: 'a/b' } });
  if (mode === 'badquery') ctx.call('ping', { path: { id: '1' }, query: { zzz: 1 } });
  if (mode === 'many') for (let index = 0; index < 25; index += 1) ctx.call('ping', { path: { id: '1' } });
  if (mode === 'catch') {
    try {
      ctx.call('ping', { path: { id: '1' } });
    } catch {
      return { messages: [], state: null, complete: true };
    }
  }
  if (mode === 'loop') for (;;);
  if (mode === 'globals') {
    const seen = [typeof fetch, typeof process, typeof console, typeof require, typeof setTimeout, typeof URL];
    return { messages: [], state: seen.join(','), complete: true };
  }
  if (mode === 'eval') return { messages: [], state: String(eval('1+1')), complete: true };
  if (mode === 'frozen') {
    ctx.settings.mode = 'x';
    return { messages: [], state: ctx.settings.mode, complete: true };
  }
  if (mode === 'future') return { messages: [message(ctx, { createdUtc: '2099-01-01T00:00:00Z' })], state: null, complete: true };
  if (mode === 'badid') return { messages: [message(ctx, { id: 'a|b' })], state: null, complete: true };
  if (mode === 'longid') return { messages: [message(ctx, { id: 'x'.repeat(60), conversation: 'y'.repeat(40) })], state: null, complete: true };
  if (mode === 'bigstate') return { messages: [], state: 'x'.repeat(2001), complete: true };
  if (mode === 'html') return { messages: [message(ctx, { text: auditus.htmlToText('<b>a</b>') })], state: null, complete: true };
  return { messages: [], state: null, complete: true };
}
