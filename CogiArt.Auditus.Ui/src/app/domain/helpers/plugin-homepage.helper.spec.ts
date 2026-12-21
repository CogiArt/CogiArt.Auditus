// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safePluginHomepage } from './plugin-homepage.helper';

describe('safePluginHomepage', () => {
  it('gives a plain https address', () => {
    expect(safePluginHomepage('https://example.org/lemmy')).toBe('https://example.org/lemmy');
  });

  it.each([null, undefined, '', 'http://example.org', 'javascript:alert(1)', 'data:text/html,x', '/relative', 'https://user:pass@example.org', 'not a url'])(
    'gives no link for %j',
    (value) => {
      expect(safePluginHomepage(value)).toBeNull();
    },
  );
});
