// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads, writes and removes Distill's own nine non-secret preferences (the "seen until" timestamp of the dashboard, the chosen
 * microphone and its name, the speech pause, the switch for speech interruption, the talk mode, the offset of the assistant bar, whether
 * it is folded to its round icon, the number of the opening of the start greeting used last) in localStorage. The colour theme, the UI
 * language and the ids of the opened explanations (distill.theme, distill.language, distill.expandedExplanations) belong to the
 * Klacks.Common library since slice 1 of its adoption, which keeps them in its own store under the same keys; each key has one owner.
 * Every access is guarded: in a private window or with blocked site data the storage throws or is missing, and the app must work
 * without it. The key is typed to the allowed keys and the value to the allowed values of that key (an ISO timestamp made by
 * toSeenUntilTimestamp, a device id made by toAudioDeviceId, a microphone name made by toAudioDeviceLabel, a number of milliseconds,
 * "on" or "off", two whole numbers "x,y", "collapsed", "0", "1" or "2"), so no page can store anything else (notes, mail) in the
 * browser.
 * @param key - One of the allowed preference keys
 * @param value - One of the allowed values of that key
 */
import { Injectable } from '@angular/core';
import { PreferenceValues } from '../../domain/models/preferences/preference-values.interface';
import { StorageKey } from '../../domain/models/preferences/storage-key.type';

@Injectable({ providedIn: 'root' })
export class PreferenceStorageService {
  read(key: StorageKey): string | null {
    try {
      return globalThis.localStorage?.getItem(key) ?? null;
    } catch {
      return null;
    }
  }

  write<TKey extends StorageKey>(key: TKey, value: PreferenceValues[TKey]): void {
    try {
      globalThis.localStorage?.setItem(key, value);
    } catch {
      return;
    }
  }

  remove(key: StorageKey): void {
    try {
      globalThis.localStorage?.removeItem(key);
    } catch {
      return;
    }
  }
}
