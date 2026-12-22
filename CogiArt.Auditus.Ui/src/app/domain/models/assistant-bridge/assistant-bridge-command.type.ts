// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a mirror asks the owner of the turn to do. A card command names the card by the key of its line and by the id the server
 * gave that card, so it can only act on the very card the owner saw in the mirror. No command carries text of a question.
 */
export type AssistantBridgeCommand =
  | { readonly command: 'stop' | 'clear' | 'setup-help' | 'notification-help' }
  | { readonly command: 'confirm' | 'cancel'; readonly key: string; readonly pendingId: string }
  | { readonly command: 'undo'; readonly key: string; readonly logId: string };
