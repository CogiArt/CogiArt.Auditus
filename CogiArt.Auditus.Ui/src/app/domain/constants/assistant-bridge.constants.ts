// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The same-origin BroadcastChannel over which the windows of Auditus inside the client shell share one assistant turn: the input
 * bar (/bar) owns it, the panel (/panel) and the text window mirror it. Message types and the commands a mirror may send.
 */
export const ASSISTANT_BRIDGE_CHANNEL = 'auditus-assistant';

export const AssistantBridgeMessageType = {
  HELLO: 'hello',
  STATE: 'state',
  LINES: 'lines',
  COMMAND: 'command',
  SIGNED_IN: 'signed-in',
  SIGNED_OUT: 'signed-out',
  PANEL_SHOWN: 'panel-shown',
  PANEL_CLOSED: 'panel-closed',
  CLOSE_PANEL: 'close-panel',
  SETTINGS_CHANGED: 'settings-changed',
} as const;

export const AssistantBridgeCommandName = {
  STOP: 'stop',
  CLEAR: 'clear',
  SETUP_HELP: 'setup-help',
  NOTIFICATION_HELP: 'notification-help',
  CONFIRM: 'confirm',
  CANCEL: 'cancel',
  UNDO: 'undo',
} as const;
