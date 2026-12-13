// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faCopy, faDownload, faKey, faLinkSlash, faTrash } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const VAULT_ICONS = {
  pair: faKey,
  download: faDownload,
  revoke: faLinkSlash,
  delete: faTrash,
  reload: COMMAND_ICONS.lookUp,
  copy: faCopy,
  copied: faCheck,
} as const;
