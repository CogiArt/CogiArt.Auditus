// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteListItem } from '../models/notes/note-list-item.interface';
import { noteOf } from '../../testing/note.testing';
import { serviceEntryLink } from './service-entry-link.helper';

const verified = (serviceKey: string, serviceEntryUrl: string | null): NoteListItem =>
  noteOf({ serviceKey, serviceName: 'Service', serviceAuthenticity: 'Verified', serviceEntryUrl });

describe('serviceEntryLink', () => {
  it.each([
    ['github', 'https://github.com/notifications'],
    ['facebook', 'https://www.facebook.com/'],
    ['instagram', 'https://www.instagram.com/'],
    ['linkedin', 'https://www.linkedin.com/feed/'],
    ['reddit', 'https://www.reddit.com/'],
    ['discord', 'https://discord.com/channels/@me'],
    ['tiktok', 'https://www.tiktok.com/'],
    ['snapchat', 'https://www.snapchat.com/web'],
    ['quora', 'https://www.quora.com/'],
    ['pinterest', 'https://www.pinterest.com/'],
    ['tumblr', 'https://www.tumblr.com/dashboard'],
    ['teams', 'https://teams.microsoft.com/'],
    ['meta', 'https://accountscenter.meta.com/password_and_security'],
  ])('gives a verified %s mail the entry page %s', (key, url) => {
    expect(serviceEntryLink(verified(key, url))).toBe(url);
  });

  it.each([
    ['facebook', 'https://accountscenter.facebook.com/password_and_security'],
    ['meta', 'https://accountscenter.meta.com/password_and_security'],
    ['github', 'https://github.com/settings/security-log'],
    ['instagram', 'https://accountscenter.instagram.com/password_and_security/login_activity/'],
  ])('gives a verified %s mail of a security sender the security page %s', (key, url) => {
    expect(serviceEntryLink({ ...verified(key, url), serviceEntryIsSecurityPage: true })).toBe(url);
  });

  it.each([
    ['a security page sent as an entry page', verified('facebook', 'https://accountscenter.facebook.com/password_and_security')],
    ['an entry page sent as a security page', { ...verified('facebook', 'https://www.facebook.com/'), serviceEntryIsSecurityPage: true }],
    ['a security page of a service without one', { ...verified('reddit', 'https://www.reddit.com/'), serviceEntryIsSecurityPage: true }],
    ['a security page on the host of another service', { ...verified('facebook', 'https://accountscenter.meta.com/password_and_security'), serviceEntryIsSecurityPage: true }],
    ['a security page of a forged mail', noteOf({ serviceKey: 'facebook', serviceName: 'Facebook', serviceAuthenticity: 'Failed', serviceEntryIsSecurityPage: true, serviceEntryUrl: 'https://accountscenter.facebook.com/password_and_security' })],
  ])('gives %s no service link', (_name, note) => {
    expect(serviceEntryLink(note)).toBeNull();
  });

  it('returns the address as the check normalises it, not the raw field', () => {
    expect(serviceEntryLink(verified('github', 'https://GitHub.COM/notifications'))).toBe('https://github.com/notifications');
  });

  it.each([
    ['a forged mail', noteOf({ serviceKey: 'github', serviceAuthenticity: 'Failed', serviceEntryUrl: 'https://github.com/notifications' })],
    ['a mail without a verdict', noteOf({ serviceKey: 'github', serviceAuthenticity: null, serviceEntryUrl: 'https://github.com/notifications' })],
    ['an ordinary mail', noteOf({})],
    ['a verified mail without an entry page', verified('github', null)],
    ['a verified mail without a service name', { ...verified('github', 'https://github.com/notifications'), serviceName: null }],
    ['a verified mail with an empty service name', { ...verified('github', 'https://github.com/notifications'), serviceName: '' }],
    ['a verified mail with an unknown key', verified('myspace', 'https://github.com/notifications')],
    ['a verified mail with an inherited object key', verified('constructor', 'https://github.com/notifications')],
    ['an entry page on the host of another service', verified('github', 'https://www.instagram.com/')],
    ['an entry page on a foreign host', verified('github', 'https://evil.example/notifications')],
    ['an entry page on a sub-domain of the host', verified('github', 'https://gist.github.com/')],
    ['an entry page over http', verified('github', 'http://github.com/notifications')],
    ['an entry page with a user name', verified('github', 'https://user@github.com/notifications')],
    ['an entry page with an own port', verified('github', 'https://github.com:8443/notifications')],
    ['a script address', verified('github', 'javascript:alert(1)')],
    ['an address that is no address', verified('github', 'github.com/notifications')],
  ])('gives %s no service link', (_name, note) => {
    expect(serviceEntryLink(note)).toBeNull();
  });
});
