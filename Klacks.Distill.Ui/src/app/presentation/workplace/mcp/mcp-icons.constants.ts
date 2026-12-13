// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faCopy, faPlus, faTrash, faTriangleExclamation, faXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const MCP_ICONS = {
  add: faPlus,
  create: faCheck,
  cancel: faXmark,
  close: faXmark,
  copy: faCopy,
  revoke: faTrash,
  reload: COMMAND_ICONS.lookUp,
  warning: faTriangleExclamation,
} as const;
