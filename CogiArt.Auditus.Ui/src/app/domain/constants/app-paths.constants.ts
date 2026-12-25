// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const AppPaths = {
  SETUP: 'setup',
  LOGIN: 'login',
  CANCEL_CHANGES: 'cancel-changes',
  DASHBOARD: 'dashboard',
  NOTES: 'notes',
  MAILBOXES: 'mailboxes',
  MESSAGES: 'messages',
  AI_SETTINGS: 'ai-settings',
  RUN: 'run',
  PROFILE: 'profile',
  SETTINGS: 'settings',
  LICENCE: 'licence',
  THIRD_PARTY_LICENCES: 'licence/third-party',
  IMPRINT: 'imprint',
  PRIVACY: 'privacy',
  BAR: 'bar',
  PANEL: 'panel',
  FROM_HOUSE: 'from-house',
} as const;

export const SETTINGS_ACCOUNTS_FRAGMENT = 'accounts';
export const SETTINGS_SPEECH_FRAGMENT = 'speech';
export const SETTINGS_NOTIFICATIONS_FRAGMENT = 'notifications';
export const SETTINGS_AI_FRAGMENT = 'ai';
export const SETTINGS_RUN_SECTION_ID = 'settings-section-run';
export const SETTINGS_MCP_SECTION_ID = 'settings-section-mcp';
export const SETTINGS_VAULT_SECTION_ID = 'settings-section-vault';

export const DEFAULT_SIGNED_IN_URL = '/dashboard';
export const LOGIN_URL = '/login';
export const SETUP_URL = '/setup';
export const FROM_HOUSE_URL = '/from-house';
export const RETURN_URL_PARAMETER = 'returnUrl';
export const BAR_URL = '/bar';
export const PANEL_URL = '/panel';
