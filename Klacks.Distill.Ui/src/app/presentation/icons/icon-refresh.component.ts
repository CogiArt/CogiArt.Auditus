// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Refresh arrows icon of the sister product's nav rail, painted in the icon colours of the active theme. It is the one symbol
 * of a pass, so a command that starts a pass shows it too; there the host colour can be overridden to inherit the command's.
 * @param selected - True paints it in the selection colour of the theme (its page is open), false in the standard colour
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { NavIcon } from './nav-icon.interface';

@Component({
  selector: 'app-icon-refresh',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    width="24"
    height="24"
    aria-hidden="true"
    focusable="false"
  >
    <g fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
      <polyline points="23 4 23 10 17 10" />
      <polyline points="1 20 1 14 7 14" />
      <path d="M3.51 9a9 9 0 0 1 14.85-3.36L23 10" />
      <path d="M20.49 15a9 9 0 0 1-14.85 3.36L1 14" />
    </g>
  </svg>`,
  styleUrl: './nav-icon.scss',
  host: { '[class.nav-icon-selected]': 'selected()' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconRefreshComponent implements NavIcon {
  readonly selected = input(false);
}
