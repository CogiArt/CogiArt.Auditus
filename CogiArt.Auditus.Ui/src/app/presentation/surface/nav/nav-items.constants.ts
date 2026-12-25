// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { IconNotesComponent } from '../../icons/icon-notes.component';
import { IconTrayComponent } from '../../icons/icon-tray.component';
import { IconRefreshComponent } from '../../icons/icon-refresh.component';
import { NavItem } from './nav-item.interface';

export const NAV_ITEMS: readonly NavItem[] = [
  { id: 'notes', path: AppPaths.NOTES, labelKey: 'nav.notes', icon: IconNotesComponent, symbol: 'notes' },
  { id: 'messages', path: AppPaths.MESSAGES, labelKey: 'nav.messages', icon: IconTrayComponent, symbol: 'tray' },
  { id: 'run', path: AppPaths.RUN, labelKey: 'nav.run', icon: IconRefreshComponent, symbol: 'refresh' },
];
