// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of the bar's turn that a mirror shows.
 * @param barVisible - The bar window is shown; a mirror refuses a question for it while it is hidden
 * @param speechFailureKey - i18n key of why the last spoken reply of the bar failed; null when it did not
 */
import { AssistantErrorCode } from '../assistant/assistant-error-code.type';

export interface AssistantBridgeState {
  readonly running: boolean;
  readonly currentSkill: string | null;
  readonly errorCode: AssistantErrorCode | null;
  readonly clearing: boolean;
  readonly actionBusy: boolean;
  readonly barVisible: boolean;
  readonly speechFailureKey: string | null;
}
