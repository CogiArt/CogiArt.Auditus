// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A message between the windows of Auditus inside the client shell. It never carries a password, token or other credential.
 */
import { AssistantMessage } from '../assistant/assistant-message.interface';
import { AssistantBridgeCommand } from './assistant-bridge-command.type';
import { AssistantBridgeSettings } from './assistant-bridge-settings.interface';
import { AssistantBridgeState } from './assistant-bridge-state.interface';

export type AssistantBridgeMessage =
  | { readonly type: 'hello' }
  | { readonly type: 'state'; readonly state: AssistantBridgeState }
  | { readonly type: 'lines'; readonly lines: readonly AssistantMessage[]; readonly replace: boolean }
  | ({ readonly type: 'command' } & AssistantBridgeCommand)
  | { readonly type: 'signed-in' }
  | { readonly type: 'signed-out' }
  | { readonly type: 'panel-shown' }
  | { readonly type: 'panel-closed' }
  | { readonly type: 'close-panel' }
  | ({ readonly type: 'settings-changed' } & AssistantBridgeSettings);
