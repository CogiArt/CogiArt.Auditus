// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where Auditus' own page holds the setting an action changes. Inside a page of several apps such an action is confirmed and undone
 * there; the kinds that are missing (mails and notes, the automatic reading and its interval, reading answers aloud) are answered where
 * the card stands.
 */
import { AppPaths, SETTINGS_AI_FRAGMENT, SETTINGS_SPEECH_FRAGMENT } from '../../../domain/constants/app-paths.constants';
import { AssistantActionKind } from '../../../domain/models/assistant/assistant-action-kind.type';

const PATH = `/${AppPaths.SETTINGS}#`;

export const ASSISTANT_ACTION_OWN_PAGE_PATHS: Partial<Record<AssistantActionKind, string>> = {
  DailyTokenLimit: `${PATH}${SETTINGS_AI_FRAGMENT}`,
  NoteLanguage: `${PATH}${SETTINGS_AI_FRAGMENT}`,
  ReplyVoice: `${PATH}${SETTINGS_SPEECH_FRAGMENT}`,
};
