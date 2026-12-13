// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faCopy, faDownload, faKey, faLinkSlash, faPen, faTrash, faXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const VAULT_ICONS = {
  pair: faKey,
  download: faDownload,
  revoke: faLinkSlash,
  rename: faPen,
  save: faCheck,
  cancel: faXmark,
  delete: faTrash,
  reload: COMMAND_ICONS.lookUp,
  copy: faCopy,
  copied: faCheck,
} as const;
