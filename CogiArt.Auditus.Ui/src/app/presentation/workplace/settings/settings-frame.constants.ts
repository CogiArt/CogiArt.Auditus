// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  AppPaths,
  SETTINGS_ACCOUNTS_FRAGMENT,
  SETTINGS_MCP_SECTION_ID,
  SETTINGS_NOTIFICATIONS_FRAGMENT,
  SETTINGS_RUN_SECTION_ID,
  SETTINGS_VAULT_SECTION_ID,
  SETTINGS_AI_FRAGMENT,
  SETTINGS_SPEECH_FRAGMENT,
} from '../../../domain/constants/app-paths.constants';

/** The event at the document by which the page around several apps opens (detail.open) or closes all sections. */
export const FOLD_ALL_EVENT = 'kc-fold-all';

const PATH = `/${AppPaths.SETTINGS}#`;

/** Where each section of the settings stands on Auditus' own page. */
export const SETTINGS_OWN_PAGE_PATHS = {
  accounts: `${PATH}${SETTINGS_ACCOUNTS_FRAGMENT}`,
  run: `${PATH}${SETTINGS_RUN_SECTION_ID}`,
  notifications: `${PATH}${SETTINGS_NOTIFICATIONS_FRAGMENT}`,
  mcp: `${PATH}${SETTINGS_MCP_SECTION_ID}`,
  vault: `${PATH}${SETTINGS_VAULT_SECTION_ID}`,
  ai: `${PATH}${SETTINGS_AI_FRAGMENT}`,
  speech: `${PATH}${SETTINGS_SPEECH_FRAGMENT}`,
} as const;
