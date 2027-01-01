// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Auditus' settings for the CogiArt.Common library: the prefix of the browser copies the library keeps (it keeps the keys
 * auditus.theme, auditus.language and auditus.expandedExplanations of earlier versions), the name the library texts use for the app and the
 * prefixes of the pseudonym tokens of the server (the voice must not cut a token such as NAME1 apart when it reads a text aloud).
 */
export const AUDITUS_STORAGE_PREFIX = 'auditus.';
export const AUDITUS_APP_NAME = 'Auditus';
export const AUDITUS_SPOKEN_TOKEN_PREFIXES: readonly string[] = ['NAME', 'MAIL', 'TEL', 'URL', 'IBAN', 'AHV', 'REF', 'ADDR'];
