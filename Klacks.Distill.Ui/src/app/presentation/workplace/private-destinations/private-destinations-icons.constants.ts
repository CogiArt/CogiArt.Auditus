// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faPen, faPlus, faTrash, faXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const PRIVATE_DESTINATIONS_ICONS = {
  check: COMMAND_ICONS.lookUp,
  approve: faPlus,
  edit: faPen,
  remove: faTrash,
  save: faCheck,
  cancel: faXmark,
  reload: COMMAND_ICONS.lookUp,
} as const;
