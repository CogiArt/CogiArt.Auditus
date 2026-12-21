// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PLUGIN_ICON_KEY } from '../../constants/account-icons.constants';
import { AccountIconKey } from './account-icon-key.type';

export type ShownAccountIconKey = AccountIconKey | typeof PLUGIN_ICON_KEY;
