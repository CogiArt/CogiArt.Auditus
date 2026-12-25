// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isAuthPageUrl, safeReturnUrl } from './return-url.helper';

describe('safeReturnUrl', () => {
  it.each(['/mailboxes', '/notes?minImportance=4', '/messages#failed', '/ai-settings', '/'])('keeps the app path %s', (url) => {
    expect(safeReturnUrl(url)).toBe(url);
  });

  it.each([
    null,
    undefined,
    '',
    '//evil.example',
    '//evil.example/notes',
    '/\\evil',
    '/\\\\evil',
    '\\evil',
    '\\\\evil.example',
    'https://evil.example',
    'javascript:alert(1)',
    'evil.example',
    '/%2F%2Fevil.example',
    '/%2f%2fevil.example',
    '/%5Cevil',
    '/%5cevil',
    '/%252F%252Fevil.example',
    '/\t/evil.example',
    '/%09/evil.example',
    '/\n/evil.example',
    '/notes\\..\\evil',
    '/%E0%A4%A',
    '/login',
    '/login/',
    '/LOGIN',
    '/login;x=1',
    '/login?returnUrl=/x',
    '/login#x',
    '/%6Cogin',
    '/setup',
    '/setup?x',
    '/setup/',
    '/from-house',
    '/from-house#back.x.y',
    '/FROM-HOUSE/',
    '/from%2Dhouse',
  ])('sends %j to the dashboard', (raw) => {
    expect(safeReturnUrl(raw)).toBe('/dashboard');
  });
});

describe('isAuthPageUrl', () => {
  it.each(['/login', '/login?returnUrl=%2Fnotes', '/login/', '/setup', '/setup#x', '/login;a=b', '/from-house', '/from-house#start.abc', '/from-house?x=1'])('recognises %s', (url) => {
    expect(isAuthPageUrl(url)).toBe(true);
  });

  it.each(['/', '/notes', '/loginx', '/setups', '/from-houses', '/mailboxes?x=/login'])('does not take %s for a sign-in page', (url) => {
    expect(isAuthPageUrl(url)).toBe(false);
  });
});
