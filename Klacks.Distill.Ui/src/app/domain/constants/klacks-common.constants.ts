// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Distill's settings for the Klacks.Common library: the prefix of the browser copies the library keeps (it keeps the keys
 * distill.theme, distill.language and distill.expandedExplanations of earlier versions), the name the library texts use for the app and the
 * prefixes of the pseudonym tokens of the server (the voice must not cut a token such as NAME1 apart when it reads a text aloud).
 */
export const DISTILL_STORAGE_PREFIX = 'distill.';
export const DISTILL_APP_NAME = 'Distill';
export const DISTILL_SPOKEN_TOKEN_PREFIXES: readonly string[] = ['NAME', 'MAIL', 'TEL', 'URL', 'IBAN', 'AHV', 'REF'];
