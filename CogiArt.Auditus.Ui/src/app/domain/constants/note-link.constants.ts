// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address of one note that another app can link to (notes/ and the identifier of the note).
 * NOTE_LINK_ID_PATTERN is the only form the identifier has: the one the assistant and MCP results carry, a GUID in lower-case
 * hex (8-4-4-4-12).
 */
export const NOTE_LINK_ID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
export const NOTE_LINK_ID_PARAMETER = 'id';
export const NOTE_LINK_NOT_FOUND_KEY = 'notes.link.not-found';
