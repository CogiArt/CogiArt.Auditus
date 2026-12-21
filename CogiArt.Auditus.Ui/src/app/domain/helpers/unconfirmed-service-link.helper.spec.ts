// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { noteOf } from '../../testing/note.testing';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { hasOpenControl } from './note-open-link.helper';
import { unconfirmedServiceLink } from './unconfirmed-service-link.helper';

const unconfirmed = (key: string, url: string | null): NoteListItem =>
  noteOf({ unconfirmedServiceKey: key, unconfirmedServiceName: 'Service', unconfirmedServiceEntryUrl: url });

describe('unconfirmedServiceLink', () => {
  it.each([
    ['instagram', 'https://www.instagram.com/'],
    ['github', 'https://github.com/notifications'],
    ['teams', 'https://teams.microsoft.com/'],
  ])('gives an unconfirmed %s mail the entry page %s', (key, url) => {
    expect(unconfirmedServiceLink(unconfirmed(key, url))).toBe(url);
  });

  it.each([
    ['a verified mail', { ...unconfirmed('instagram', 'https://www.instagram.com/'), serviceAuthenticity: 'Verified' as const }],
    ['a forged mail', { ...unconfirmed('instagram', 'https://www.instagram.com/'), serviceAuthenticity: 'Failed' as const }],
    ['an ordinary mail', noteOf({})],
    ['a mail without an entry page', unconfirmed('instagram', null)],
    ['a mail without a service name', { ...unconfirmed('instagram', 'https://www.instagram.com/'), unconfirmedServiceName: null }],
    ['an unknown key', unconfirmed('myspace', 'https://www.instagram.com/')],
    ['an inherited object key', unconfirmed('constructor', 'https://www.instagram.com/')],
    ['an entry page on the host of another service', unconfirmed('instagram', 'https://github.com/')],
    ['an entry page on a foreign host', unconfirmed('instagram', 'https://evil.example/')],
    ['an entry page over http', unconfirmed('instagram', 'http://www.instagram.com/')],
    ['a script address', unconfirmed('instagram', 'javascript:alert(1)')],
  ])('gives %s no neutral link', (_name, note) => {
    expect(unconfirmedServiceLink(note)).toBeNull();
  });

  it('counts as an open control for a note without a mail link', () => {
    expect(hasOpenControl(unconfirmed('instagram', 'https://www.instagram.com/'), null)).toBe(true);
  });
});
