// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HeaderSearch } from './header-search.interface';

export const HEADER_SEARCH_ROUTE_DATA = 'search';
export const HEADER_SEARCH_DEBOUNCE_MS = 300;

export const NOTES_HEADER_SEARCH: HeaderSearch = { placeholderKey: 'header.search.notes' };
export const MESSAGES_HEADER_SEARCH: HeaderSearch = { placeholderKey: 'header.search.messages' };
