// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faCheck,
  faCircleCheck,
  faCircleExclamation,
  faComments,
  faLink,
  faLinkSlash,
  faPaperPlane,
  faSpinner,
  faTrash,
  faXmark,
} from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const OWNER_NOTIFICATION_ICONS = {
  save: faCheck,
  confirm: faCheck,
  cancel: faXmark,
  connect: faLink,
  disconnect: faLinkSlash,
  remove: faTrash,
  test: faPaperPlane,
  reload: COMMAND_ICONS.lookUp,
  ready: faCircleCheck,
  problem: faCircleExclamation,
  loading: faSpinner,
  assistant: faComments,
} as const;
