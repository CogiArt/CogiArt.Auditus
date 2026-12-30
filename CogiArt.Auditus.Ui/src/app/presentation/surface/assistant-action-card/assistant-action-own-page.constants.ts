// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where Auditus' own page holds the setting an action changes. Inside a page of several apps such an action is confirmed and undone
 * there; the kinds that are missing (mails and notes, the automatic reading and its interval, reading answers aloud) are answered where
 * the card stands. The briefing settings stand in the section of the pass; the language of the notification messages follows the UI
 * language chosen in the profile. The assistant cannot propose these three so far; they are listed because the API would refuse them.
 */
import {
  AppPaths,
  SETTINGS_AI_FRAGMENT,
  SETTINGS_RUN_SECTION_ID,
  SETTINGS_SPEECH_FRAGMENT,
} from '../../../domain/constants/app-paths.constants';
import { AssistantActionKind } from '../../../domain/models/assistant/assistant-action-kind.type';

const PATH = `/${AppPaths.SETTINGS}#`;

type OwnPageKind = AssistantActionKind | 'BriefingSentence' | 'BriefingPause' | 'NotificationLanguage';

export const ASSISTANT_ACTION_OWN_PAGE_PATHS: Partial<Record<OwnPageKind, string>> = {
  DailyTokenLimit: `${PATH}${SETTINGS_AI_FRAGMENT}`,
  NoteLanguage: `${PATH}${SETTINGS_AI_FRAGMENT}`,
  ReplyVoice: `${PATH}${SETTINGS_SPEECH_FRAGMENT}`,
  BriefingSentence: `${PATH}${SETTINGS_RUN_SECTION_ID}`,
  BriefingPause: `${PATH}${SETTINGS_RUN_SECTION_ID}`,
  NotificationLanguage: `/${AppPaths.PROFILE}`,
};
