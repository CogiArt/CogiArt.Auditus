// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Type } from '@angular/core';
import { NavIcon } from '../../icons/nav-icon.interface';

export interface NavItem {
  readonly id: string;
  readonly path: string;
  readonly labelKey: string;
  readonly icon: Type<NavIcon>;
  /** Name of the symbol the shared settings and profile draw for this page; without one the page is missing there. */
  readonly symbol: string;
}
