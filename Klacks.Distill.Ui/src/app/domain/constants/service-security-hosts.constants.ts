// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The exact host of the fixed security page of every service that has one, keyed by service key: the hosts of the API's KnownServices
 * security pages (docs/api.md, serviceEntryIsSecurityPage). A verified mail of a confirmed security sender opens that page only on
 * this host; a host missing here only hides the link, it never widens what the API sends.
 */
export const SERVICE_SECURITY_HOSTS: ReadonlyMap<string, string> = new Map<string, string>([
  ['github', 'github.com'],
  ['facebook', 'accountscenter.facebook.com'],
  ['instagram', 'accountscenter.instagram.com'],
  ['linkedin', 'www.linkedin.com'],
  ['pinterest', 'www.pinterest.com'],
  ['meta', 'accountscenter.meta.com'],
]);
