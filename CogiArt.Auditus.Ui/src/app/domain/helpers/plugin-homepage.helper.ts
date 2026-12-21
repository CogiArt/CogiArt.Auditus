// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The homepage a channel plugin names, as a link only when it is a plain https address without a user name or password in it;
 * anything else (http, javascript:, a relative path, an address that does not parse) gives null, so the page shows no link. The text
 * comes from the plugin and is untrusted.
 * @param value - The homepage the API delivered for the plugin
 */
const HTTPS_PROTOCOL = 'https:';

export function safePluginHomepage(value: string | null | undefined): string | null {
  if (!value) return null;
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== '' || url.password !== '' || url.hostname === '') return null;
  return url.href;
}
