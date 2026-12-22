// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The settings the owner changed in the text window that the other windows read only when they start. None of them is a secret.
 * A message carries only what changed, so a value the sender holds from before never overwrites what another window chose since.
 * The speech choices that live on the server are not carried: every message also says to read them again.
 */
export interface AssistantBridgeSettings {
  readonly theme?: string;
  readonly language?: string;
  readonly talkMode?: boolean;
  readonly bargeIn?: boolean;
  readonly pauseMs?: number;
}
