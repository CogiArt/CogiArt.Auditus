// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The sections of Auditus' own settings and profile as the frame names them to a house (one settings page for all apps): each one is
 * a page of Auditus and, on the settings page, the block it opens. Without a house nothing of this is sent. The ids must differ from
 * the page ids of the rail.
 */
import {
  AppPaths,
  SETTINGS_ACCOUNTS_FRAGMENT,
  SETTINGS_AI_FRAGMENT,
  SETTINGS_MCP_SECTION_ID,
  SETTINGS_NOTIFICATIONS_FRAGMENT,
  SETTINGS_RUN_SECTION_ID,
  SETTINGS_SPEECH_FRAGMENT,
  SETTINGS_VAULT_SECTION_ID,
} from '../../../domain/constants/app-paths.constants';

const SETTINGS_PATH = `/${AppPaths.SETTINGS}`;
const PROFILE_PATH = `/${AppPaths.PROFILE}`;

export const FRAME_SETTINGS_SECTIONS = [
  { id: 'ai', labelKey: 'settings.section.ai', path: SETTINGS_PATH, fragment: SETTINGS_AI_FRAGMENT },
  { id: 'speech', labelKey: 'settings.section.speech', path: SETTINGS_PATH, fragment: SETTINGS_SPEECH_FRAGMENT },
  { id: 'accounts', labelKey: 'settings.section.accounts', path: SETTINGS_PATH, fragment: SETTINGS_ACCOUNTS_FRAGMENT },
  { id: 'polling', labelKey: 'settings.section.run', path: SETTINGS_PATH, fragment: SETTINGS_RUN_SECTION_ID },
  { id: 'notifications', labelKey: 'settings.section.notifications', path: SETTINGS_PATH, fragment: SETTINGS_NOTIFICATIONS_FRAGMENT },
  { id: 'mcp', labelKey: 'settings.section.mcp', path: SETTINGS_PATH, fragment: SETTINGS_MCP_SECTION_ID },
  { id: 'vault', labelKey: 'settings.section.vault', path: SETTINGS_PATH, fragment: SETTINGS_VAULT_SECTION_ID },
  { id: 'security', labelKey: 'profile.section.security', path: PROFILE_PATH, fragment: undefined },
] as const;
