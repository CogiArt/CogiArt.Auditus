// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The fixed texts of the card for the AI of the common settings: why nothing is offered, why a choice pauses, what a refusal means. */
import { HttpStatus } from '../../../../domain/constants/http-status.constants';
import { SharedAiOutcome } from '../../../../domain/models/llm/shared-ai-outcome.type';
import { SharedAiPause } from '../../../../domain/models/llm/shared-ai-pause.type';

export const SHARED_AI_OUTCOME_KEYS: Readonly<Record<Exclude<SharedAiOutcome, 'Content'>, string>> = {
  NotPaired: 'ai-settings.shared.outcome.not-paired',
  Unreachable: 'ai-settings.shared.outcome.unreachable',
  Unreadable: 'ai-settings.shared.outcome.unreadable',
  Revoked: 'ai-settings.shared.outcome.revoked',
  NotGranted: 'ai-settings.shared.outcome.not-granted',
};

export const SHARED_AI_PAUSE_KEYS: Readonly<Record<Exclude<SharedAiPause, 'None'>, string>> = {
  NotPaired: 'ai-settings.shared.pause.not-paired',
  Revoked: 'ai-settings.shared.pause.revoked',
  NotGranted: 'ai-settings.shared.pause.not-granted',
  ProviderGone: 'ai-settings.shared.pause.provider-gone',
  Changed: 'ai-settings.shared.pause.changed',
  Locked: 'ai-settings.shared.pause.locked',
  Unconfirmed: 'ai-settings.shared.pause.unconfirmed',
};

/** What follows a pause where choosing again is not the next step. */
export const SHARED_AI_PAUSE_EFFECT_KEYS: Readonly<Partial<Record<SharedAiPause, string>>> = {
  Unconfirmed: 'ai-settings.shared.pause.effect-waiting',
  Locked: 'ai-settings.shared.pause.effect-locked',
};

export const SHARED_AI_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'ai-settings.shared.error.address',
  [HttpStatus.CONFLICT]: 'ai-settings.shared.error.changed',
};
