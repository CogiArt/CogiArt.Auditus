// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a router URL is one of the pages the client shell shows in a window of its own without the page frame (the input
 * bar and the panel). Such a page never leaves its route.
 * @param url - A router URL, with query and fragment
 */
import { BAR_URL, PANEL_URL } from '../constants/app-paths.constants';
import { pathWithoutQuery } from './api-url.helper';

export function isShellPageUrl(url: string): boolean {
  const path = pathWithoutQuery(url);
  return path === BAR_URL || path === PANEL_URL;
}
