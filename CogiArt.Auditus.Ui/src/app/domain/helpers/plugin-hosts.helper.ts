// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The hosts a channel plugin contacts, in the order the install preview shows them: the fixed public hosts first (sorted), then the
 * placeholder of the server the owner enters for an account (written as {key} in the manifest), which the page names in words.
 * @param hosts - The hosts of the plugin's routes as the API delivered them
 * @param host - One host of that list
 */
const PLACEHOLDER = /^\{[A-Za-z0-9_-]+\}$/;

export function isHostPlaceholder(host: string): boolean {
  return PLACEHOLDER.test(host);
}

export function orderedPluginHosts(hosts: readonly string[]): readonly string[] {
  const unique = [...new Set(hosts)];
  const fixed = unique.filter((host) => !isHostPlaceholder(host)).sort();
  const entered = unique.filter((host) => isHostPlaceholder(host));
  return [...fixed, ...entered];
}
