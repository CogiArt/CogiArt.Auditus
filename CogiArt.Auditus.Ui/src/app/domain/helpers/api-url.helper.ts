// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a request URL is an API call of Auditus (same origin, path below /api).
 * @param url - The URL as passed to HttpClient (Auditus always uses absolute paths such as /api/notes)
 */
import { ApiRoutes } from '../constants/api-routes.constants';

const QUERY_OR_FRAGMENT = /[?#]/;

export function isApiUrl(url: string): boolean {
  return url === ApiRoutes.PREFIX || url.startsWith(`${ApiRoutes.PREFIX}/`) || url.startsWith(`${ApiRoutes.PREFIX}?`);
}

/**
 * The path of a URL without its query and fragment.
 * @param url - A path as the app uses it, for example /api/session?x=1
 */
export function pathWithoutQuery(url: string): string {
  return url.split(QUERY_OR_FRAGMENT)[0];
}

/** The address of an API route for what the browser loads itself: base takes the place of the API prefix (inside a page of several apps it names the app). */
export const openedApiUrl = (url: string, base: string): string => base + url.slice(ApiRoutes.PREFIX.length);
