// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { toSeenUntilTimestamp } from '../../domain/helpers/seen-mark.helper';
import { PreferenceStorageService } from './preference-storage.service';

describe('PreferenceStorageService', () => {
  let storage: PreferenceStorageService;

  beforeEach(() => {
    globalThis.localStorage.clear();
    storage = TestBed.inject(PreferenceStorageService);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    globalThis.localStorage.clear();
  });

  it('no longer holds the language, the theme or the open explanations: the CogiArt.Common library keeps them (compile-level proof)', () => {
    const writeLanguage = (): void => {
      // @ts-expect-error -- the UI language belongs to the library's own store
      storage.write('auditus.language', 'de');
    };
    const readTheme = (): string | null => {
      // @ts-expect-error -- the colour theme belongs to the library's own store
      return storage.read('auditus.theme');
    };
    const readExplanations = (): string | null => {
      // @ts-expect-error -- the open explanations belong to the library's own store
      return storage.read('auditus.expandedExplanations');
    };

    expect([writeLanguage, readTheme, readExplanations].every((attempt) => typeof attempt === 'function')).toBe(true);
  });

  it('writes and reads the seen-until timestamp of the dashboard', () => {
    storage.write(StorageKeys.NOTES_SEEN_UNTIL, toSeenUntilTimestamp(Date.UTC(2026, 10, 28, 9, 30)));

    expect(storage.read(StorageKeys.NOTES_SEEN_UNTIL)).toBe('2026-11-28T09:30:00.000Z');
  });

  it('removes nothing, without throwing, when the browser storage throws', () => {
    vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(() => {
      throw new Error('blocked');
    });

    expect(() => storage.remove(StorageKeys.ASSISTANT_BAR_OFFSET)).not.toThrow();
  });

  it('reads nothing and writes nothing, without throwing, when the browser storage throws', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });

    expect(() => storage.write(StorageKeys.NOTES_SEEN_UNTIL, toSeenUntilTimestamp(0))).not.toThrow();
    expect(storage.read(StorageKeys.NOTES_SEEN_UNTIL)).toBeNull();
  });

  it('writes, reads and removes the offset of the assistant bar', () => {
    storage.write(StorageKeys.ASSISTANT_BAR_OFFSET, '-40,-120');
    expect(storage.read(StorageKeys.ASSISTANT_BAR_OFFSET)).toBe('-40,-120');

    storage.remove(StorageKeys.ASSISTANT_BAR_OFFSET);

    expect(storage.read(StorageKeys.ASSISTANT_BAR_OFFSET)).toBeNull();
  });

  it('writes, reads and removes the folded state of the assistant bar', () => {
    storage.write(StorageKeys.ASSISTANT_BAR_COLLAPSED, 'collapsed');
    expect(storage.read(StorageKeys.ASSISTANT_BAR_COLLAPSED)).toBe('collapsed');

    storage.remove(StorageKeys.ASSISTANT_BAR_COLLAPSED);

    expect(storage.read(StorageKeys.ASSISTANT_BAR_COLLAPSED)).toBeNull();
  });

  it('does not accept a key outside the allowed preference keys (compile-level proof)', () => {
    const writeForeignKey = (): void => {
      // @ts-expect-error -- only the listed preference keys may be stored
      storage.write('auditus.notes', 'a note');
    };
    const readForeignKey = (): string | null => {
      // @ts-expect-error -- only the listed preference keys may be stored
      return storage.read('auditus.notes');
    };

    expect(writeForeignKey).toBeTypeOf('function');
    expect(readForeignKey).toBeTypeOf('function');
  });

  it('does not accept a value that is not an allowed preference value of that key (compile-level proof)', () => {
    const notes = [{ title: 'a note', body: 'mail text' }];
    const writeNotesAsCollapsed = (): void => {
      // @ts-expect-error -- the folded state is 'collapsed', never free text
      storage.write(StorageKeys.ASSISTANT_BAR_COLLAPSED, JSON.stringify(notes));
    };
    const writeNotesAsSeenMark = (): void => {
      // @ts-expect-error -- the seen-until mark is a timestamp made by toSeenUntilTimestamp, never free text
      storage.write(StorageKeys.NOTES_SEEN_UNTIL, JSON.stringify(notes));
    };

    for (const attempt of [writeNotesAsCollapsed, writeNotesAsSeenMark]) {
      expect(attempt).toBeTypeOf('function');
    }
  });
});
