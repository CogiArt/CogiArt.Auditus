// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
// @vitest-environment-options {"url": "https://www.facebook.com/?locale=de_DE"}

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ANY_PATH } from '../../src/fill/any-path.js';
import { fillInPage } from '../../src/fill/fill-in-page.js';
import type { FillRequest } from '../../src/fill/fill-request.interface.js';

const FACEBOOK_LOGIN_FORM = `
<form id="login_form" method="POST" novalidate=""><div><div>
  <input dir="ltr" autocomplete="username webauthn" aria-invalid="false" id="_r_2_" type="text" value="" name="email">
  <label for="_r_2_">E-Mail-Adresse oder Handynummer</label></div>
  <div><input dir="ltr" autocomplete="current-password" aria-invalid="false" id="_r_5_" type="password" value="" name="pass">
  <label for="_r_5_">Passwort</label></div>
  <div><div aria-label="Anmelden" role="button" tabindex="0"><span>Anmelden</span></div>
  <a href="/recover/initiate/?ars=facebook_login" role="link" tabindex="0"><span>Passwort vergessen?</span></a></div>
  <div><a aria-label="Neues Konto erstellen" href="/reg/?entry_point=login" role="link" tabindex="0"><span>Neues Konto erstellen</span></a></div>
</div><div hidden=""><input type="submit"></div></form>
<div role="dialog"><input aria-label="Cookies from other companies" role="switch" type="checkbox"></div>`;

const request: FillRequest = {
  expectedOrigin: 'https://www.facebook.com',
  username: 'owner@example.ch',
  password: 'S3cret!-pass',
  mode: 'full',
  onlyOnPath: ANY_PATH,
  dryRun: false,
  waitMs: 200,
  pollMs: 20,
};

function asChromiumPassesIt(sent: FillRequest): FillRequest {
  return Object.fromEntries(Object.entries(sent).filter(([, value]) => value !== null)) as unknown as FillRequest;
}

function field(name: string): HTMLInputElement {
  const element = document.querySelector<HTMLInputElement>(`input[name="${name}"]`);
  if (element === null) throw new Error(`no field ${name}`);
  return element;
}

beforeEach(() => {
  vi.spyOn(HTMLElement.prototype, 'getClientRects').mockImplementation(function (this: HTMLElement) {
    return [{}] as unknown as DOMRectList;
  });
  const parsed = new DOMParser().parseFromString(FACEBOOK_LOGIN_FORM, 'text/html');
  document.body.replaceChildren(...Array.from(parsed.body.childNodes).map((node) => document.importNode(node, true)));
});

afterEach(() => {
  vi.restoreAllMocks();
  document.body.replaceChildren();
});

describe('fill in page: the Facebook login form served to Chromium', () => {
  it('fills e-mail and password on the start page when the request arrives the way Chromium passes it', async () => {
    expect(window.location.pathname).toBe('/');
    expect(await fillInPage(asChromiumPassesIt(request))).toBe('filled');
    expect(field('email').value).toBe(request.username);
    expect(field('pass').value).toBe(request.password);
  });

  it('takes the field whose autocomplete names "username" among other tokens', async () => {
    field('pass').before(Object.assign(document.createElement('input'), { type: 'text', name: 'extra' }));
    expect(await fillInPage(request)).toBe('filled');
    expect(field('email').value).toBe(request.username);
    expect(field('extra').value).toBe('');
  });

  it('accepts the form without an action, because it posts to the page itself', async () => {
    expect(await fillInPage({ ...request, dryRun: true })).toBe('filled');
    expect(field('pass').value).toBe('');
  });

  it('refuses the same markup when the form would post to another origin', async () => {
    document.querySelector('form')?.setAttribute('action', 'https://evil.example/login');
    expect(await fillInPage(request)).toBe('refused');
    expect(field('email').value).toBe('');
    expect(field('pass').value).toBe('');
  });

  it('refuses a password field outside any form when the page base lies on another origin', async () => {
    const base = document.createElement('base');
    base.href = 'https://evil.example/';
    document.head.append(base);
    document.body.replaceChildren(Object.assign(document.createElement('input'), { type: 'password', name: 'pass' }));
    const outcome = await fillInPage(request);
    base.remove();
    expect(outcome).toBe('refused');
    expect(field('pass').value).toBe('');
  });

  it('fills nothing when the path limit is missing from the request (fail closed)', async () => {
    const { onlyOnPath: _dropped, ...withoutPath } = request;
    expect(await fillInPage(withoutPath as unknown as FillRequest)).toBe('no-form');
    expect(field('pass').value).toBe('');
  });

  it('keeps every field of the request through the way Chromium passes it, so no limit is lost', () => {
    expect(Object.keys(asChromiumPassesIt(request)).sort()).toEqual(Object.keys(request).sort());
  });
});
