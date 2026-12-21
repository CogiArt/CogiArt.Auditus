// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import type { Pairing } from '../../src/background/pairing.interface.js';
import { classifySender } from '../../src/background/sender-classifier.js';

const RUNTIME_ID = 'abcdefghijklmnopabcdefghijklmnop';
const OTHER_ID = 'ponmlkjihgfedcbaponmlkjihgfedcba';
const EXTENSION_ORIGIN = `chrome-extension://${RUNTIME_ID}`;
const pairing: Pairing = {
  auditusOrigin: 'http://127.0.0.1:5080',
  deviceId: '7c9e6679-7425-40de-944b-e07fc1f90ae7',
  token: 'auditus_vault_0123456789abcdef',
  invalid: false,
};
const auditusSender = { id: RUNTIME_ID, tab: { id: 7 }, frameId: 0, origin: pairing.auditusOrigin, url: `${pairing.auditusOrigin}/notes` };

const FIREFOX_ADDON_ID = 'auditus-vault@klacks.example';
const FIREFOX_ORIGIN = 'moz-extension://3f2a1b4c-5d6e-4f70-8a9b-0c1d2e3f4a5b';
const OTHER_FIREFOX_ORIGIN = 'moz-extension://99999999-5d6e-4f70-8a9b-0c1d2e3f4a5b';

function classify(sender: object, withPairing: Pairing | null = pairing): string {
  return classifySender(sender as chrome.runtime.MessageSender, withPairing, RUNTIME_ID, `${EXTENSION_ORIGIN}/`);
}

function classifyInFirefox(sender: object): string {
  return classifySender(sender as chrome.runtime.MessageSender, pairing, FIREFOX_ADDON_ID, `${FIREFOX_ORIGIN}/`);
}

describe('classifySender', () => {
  it('1. recognises the extension\'s own pages, in a tab or in the popup', () => {
    expect(classify({ id: RUNTIME_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/manage.html` })).toBe('extension-page');
    expect(classify({ id: RUNTIME_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/manage.html`, tab: { id: 3 }, frameId: 0 })).toBe('extension-page');
    expect(classify({ id: RUNTIME_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/popup.html` }, null)).toBe('extension-page');
    expect(classify({ id: RUNTIME_ID, url: `${EXTENSION_ORIGIN}/pages/popup.html` })).toBe('extension-page');
  });

  it('2. recognises the top frame of the paired Auditus page', () => {
    expect(classify(auditusSender)).toBe('auditus-page');
    expect(classify({ ...auditusSender, origin: undefined })).toBe('auditus-page');
    expect(classify({ ...auditusSender, url: undefined })).toBe('auditus-page');
  });

  it.each([
    ['a subframe', { ...auditusSender, frameId: 2 }],
    ['no frame id', { ...auditusSender, frameId: undefined }],
    ['no tab', { ...auditusSender, tab: undefined }],
    ['a foreign origin', { ...auditusSender, origin: 'https://evil.example', url: 'https://evil.example/notes' }],
    ['another port of the same host', { ...auditusSender, origin: 'http://127.0.0.1:3000', url: 'http://127.0.0.1:3000/notes' }],
    ['the other local host name', { ...auditusSender, origin: 'http://localhost:5080', url: 'http://localhost:5080/notes' }],
    ['an origin and an address that disagree', { ...auditusSender, url: 'https://evil.example/notes' }],
    ['an address that only starts like Auditus', { ...auditusSender, origin: undefined, url: 'http://127.0.0.1:5080.evil.example/notes' }],
    ['neither origin nor address', { ...auditusSender, origin: undefined, url: undefined }],
    ['an opaque origin', { ...auditusSender, origin: 'null', url: 'about:blank' }],
    ['another extension', { ...auditusSender, id: OTHER_ID }],
    ['no extension id', { ...auditusSender, id: undefined }],
  ])('3. treats %s as unknown', (_name, sender) => {
    expect(classify(sender)).toBe('unknown');
  });

  it('3. treats the Auditus page as unknown without a pairing or with a refused one', () => {
    expect(classify(auditusSender, null)).toBe('unknown');
    expect(classify(auditusSender, { ...pairing, invalid: true })).toBe('unknown');
  });

  it('never takes a web page or another extension for an extension page', () => {
    expect(classify({ id: OTHER_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/manage.html` })).toBe('unknown');
    expect(classify({ id: RUNTIME_ID, origin: `chrome-extension://${OTHER_ID}`, url: `chrome-extension://${OTHER_ID}/x.html` })).toBe('unknown');
    expect(classify({ id: RUNTIME_ID, origin: 'https://evil.example', url: `${EXTENSION_ORIGIN}/pages/manage.html` })).toBe('unknown');
    expect(classify({ id: RUNTIME_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/manage.html`, tab: { id: 3 }, frameId: 4 })).toBe('unknown');
    expect(classify({ id: RUNTIME_ID })).toBe('unknown');
  });

  it('recognises the own pages in Firefox by the per-install origin, not by the add-on id', () => {
    expect(classifyInFirefox({ id: FIREFOX_ADDON_ID, origin: FIREFOX_ORIGIN, url: `${FIREFOX_ORIGIN}/pages/manage.html` })).toBe('extension-page');
    expect(classifyInFirefox({ id: FIREFOX_ADDON_ID, url: `${FIREFOX_ORIGIN}/pages/popup.html` })).toBe('extension-page');
    expect(classifyInFirefox({ ...auditusSender, id: FIREFOX_ADDON_ID })).toBe('auditus-page');
  });

  it('never takes another Firefox install, a rebuilt id origin or another extension for an own page in Firefox', () => {
    expect(classifyInFirefox({ id: FIREFOX_ADDON_ID, origin: OTHER_FIREFOX_ORIGIN, url: `${OTHER_FIREFOX_ORIGIN}/x.html` })).toBe('unknown');
    expect(classifyInFirefox({ id: FIREFOX_ADDON_ID, url: `moz-extension://${FIREFOX_ADDON_ID}/pages/manage.html` })).toBe('unknown');
    expect(classifyInFirefox({ id: 'other@example', origin: FIREFOX_ORIGIN, url: `${FIREFOX_ORIGIN}/pages/manage.html` })).toBe('unknown');
  });

  it('never takes anything for an own page when the base address cannot be read', () => {
    const sender = { id: RUNTIME_ID, origin: 'null', url: 'about:blank' };
    expect(classifySender(sender as chrome.runtime.MessageSender, pairing, RUNTIME_ID, 'not a url')).toBe('unknown');
    const web = { id: RUNTIME_ID, origin: 'https://evil.example', url: 'https://evil.example/x' };
    expect(classifySender(web as chrome.runtime.MessageSender, null, RUNTIME_ID, 'https://evil.example/')).toBe('unknown');
    const hostless = { id: RUNTIME_ID, url: 'moz-extension:///pages/manage.html' };
    expect(classifySender(hostless as chrome.runtime.MessageSender, null, RUNTIME_ID, 'moz-extension:///')).toBe('unknown');
  });
});
