// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCopy, faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const MCP_ICONS = {
  copy: faCopy,
  reload: COMMAND_ICONS.lookUp,
  warning: faTriangleExclamation,
} as const;
