// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faCalendarDays,
  faChartColumn,
  faCheck,
  faChevronRight,
  faEnvelope,
  faEye,
  faFileLines,
  faInbox,
  faSpinner,
  faTriangleExclamation,
} from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';

export const DASHBOARD_ICONS = {
  notes: faFileLines,
  deadlines: faCalendarDays,
  queue: faInbox,
  chart: faChartColumn,
  importance: faTriangleExclamation,
  accounts: faEnvelope,
  warning: faTriangleExclamation,
  view: faEye,
  seen: faCheck,
  open: faChevronRight,
  reload: COMMAND_ICONS.lookUp,
  running: faSpinner,
} as const;

export const DASHBOARD_ICON_SIZES = {
  topNoteAccount: 26,
  accountTile: 52,
} as const;
