// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isHostPlaceholder, orderedPluginHosts } from './plugin-hosts.helper';

describe('plugin hosts', () => {
  it('knows the placeholder of a host the owner enters', () => {
    expect(isHostPlaceholder('{server}')).toBe(true);
    expect(isHostPlaceholder('{instance_host}')).toBe(true);
    expect(isHostPlaceholder('api.example.org')).toBe(false);
    expect(isHostPlaceholder('{server}.example.org')).toBe(false);
    expect(isHostPlaceholder('{}')).toBe(false);
  });

  it('lists the fixed hosts first, sorted and once each, and the entered server after them', () => {
    expect(orderedPluginHosts(['{server}', 'b.example.org', 'a.example.org', 'b.example.org'])).toEqual(['a.example.org', 'b.example.org', '{server}']);
    expect(orderedPluginHosts([])).toEqual([]);
  });
});
