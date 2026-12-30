// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Words one entry of the action log for the owner: what was changed, the value before and after, from where, and how it ended. A kind,
 * origin or outcome this build does not know gets a neutral wording. An entry that changed nothing shows no values, only how it ended.
 * Work on mails and notes is worded as on its card; a note entry that names no direction or no note is named without both.
 * @param item - The entry as the server sends it
 * @param language - UI language for numbers and language names
 */
import { AssistantActionKind } from '../models/assistant/assistant-action-kind.type';
import { AssistantActionLogItem } from '../models/assistant/assistant-action-log-item.interface';
import { ChangeLogEntry } from '../models/assistant/change-log-entry.interface';
import { ChangeLogValue } from '../models/assistant/change-log-value.type';
import { actionStateKey, actionTextKey, stateOfOutcome } from './assistant-action.helper';
import { formatCount } from './number-format.helper';

const CARD_WORDED_KINDS: readonly AssistantActionKind[] = ['FetchNow', 'NotesDone', 'NotesKeptOpen'];

const WHAT_KEYS: Readonly<Record<string, string>> = {
  DailyTokenLimit: 'settings.changes.what.daily-token-limit',
  NoteLanguage: 'settings.changes.what.note-language',
  SpokenReplies: 'settings.changes.what.spoken-replies',
  ReplyVoice: 'settings.changes.what.reply-voice',
  AutomaticReading: 'settings.changes.what.automatic-reading',
  ReadingInterval: 'settings.changes.what.reading-interval',
  BriefingSentence: 'settings.changes.what.briefing-sentence',
  BriefingPause: 'settings.changes.what.briefing-pause',
  NotificationLanguage: 'settings.changes.what.notification-language',
};

const NOTE_WHAT_KEYS: Readonly<Record<string, string>> = {
  NotesDone: 'settings.changes.what.notes-done',
  NotesKeptOpen: 'settings.changes.what.notes-kept-open',
};

const ORIGIN_KEYS: Readonly<Record<string, string>> = {
  SettingsPage: 'settings.changes.origin.settings-page',
  Direct: 'settings.changes.origin.direct',
  ConfirmIcon: 'settings.changes.origin.confirm-icon',
  ConfirmMessage: 'settings.changes.origin.confirm-message',
  Undo: 'settings.changes.origin.undo',
};

const VOICE_KEYS: Readonly<Record<string, string>> = {
  'supertonic:F1': 'settings.speech.voice-f1',
  'supertonic:F2': 'settings.speech.voice-f2',
  'supertonic:F3': 'settings.speech.voice-f3',
  'supertonic:F4': 'settings.speech.voice-f4',
  'supertonic:F5': 'settings.speech.voice-f5',
  'supertonic:M1': 'settings.speech.voice-m1',
  'supertonic:M2': 'settings.speech.voice-m2',
  'supertonic:M3': 'settings.speech.voice-m3',
  'supertonic:M4': 'settings.speech.voice-m4',
  'supertonic:M5': 'settings.speech.voice-m5',
};

const KNOWN_OUTCOMES: readonly string[] = [
  'Executed',
  'AlreadyRunning',
  'NothingToChange',
  'TargetGone',
  'Refused',
  'Failed',
  'ChangedMeanwhile',
  'Cancelled',
];

const WHAT_FALLBACK_KEY = 'settings.changes.what.unknown';
const ORIGIN_FALLBACK_KEY = 'settings.changes.origin.unknown';
const OUTCOME_FALLBACK_KEY = 'settings.changes.outcome-unknown';
const UNDONE_KEY = 'assistant.action.state.undone';
const EXECUTED_STATE = 'executed';
const DIGITS = /^\d+$/;

const ownValue = (map: Readonly<Record<string, string>>, key: string): string | null => (Object.hasOwn(map, key) ? map[key] : null);

const languageName = (code: string, language: string): string => {
  try {
    return new Intl.DisplayNames([language], { type: 'language' }).of(code) ?? code;
  } catch {
    return code;
  }
};

const flagValue = (value: string): ChangeLogValue => {
  if (value === 'true') return { key: 'settings.changes.value.on' };
  if (value === 'false') return { key: 'settings.changes.value.off' };
  return { text: value };
};

function valueOf(kind: string, value: string, language: string): ChangeLogValue {
  switch (kind) {
    case 'SpokenReplies':
    case 'AutomaticReading':
    case 'BriefingSentence':
      return flagValue(value);
    case 'DailyTokenLimit':
      if (value === '0') return { key: 'settings.changes.value.ai-off' };
      return { text: DIGITS.test(value) ? formatCount(Number(value), language) : value };
    case 'ReadingInterval':
      return { key: 'settings.changes.value.minutes', params: { count: value } };
    case 'BriefingPause':
      return { key: 'settings.changes.value.hours', params: { count: value } };
    case 'NoteLanguage':
    case 'NotificationLanguage':
      return { text: languageName(value, language) };
    case 'ReplyVoice': {
      const key = ownValue(VOICE_KEYS, value);
      return key ? { key } : { text: value };
    }
    default:
      return { text: value };
  }
}

function whatKeyOf(item: AssistantActionLogItem): string {
  const noteKey = ownValue(NOTE_WHAT_KEYS, item.kind);
  if (noteKey && (item.targetCount <= 0 || (item.afterValue !== 'true' && item.afterValue !== 'false'))) return noteKey;
  const cardKind = CARD_WORDED_KINDS.find((kind) => kind === item.kind);
  if (cardKind) return actionTextKey({ kind: cardKind, value: item.afterValue });
  return ownValue(WHAT_KEYS, item.kind) ?? WHAT_FALLBACK_KEY;
}

function stateKeyOf(item: AssistantActionLogItem): string | null {
  if (!KNOWN_OUTCOMES.includes(item.outcome)) return OUTCOME_FALLBACK_KEY;
  const state = stateOfOutcome(item.outcome);
  if (state !== EXECUTED_STATE) return actionStateKey({ state });
  return item.undone ? UNDONE_KEY : null;
}

export function changeLogEntryOf(item: AssistantActionLogItem, language: string): ChangeLogEntry {
  const changed =
    item.outcome === 'Executed' &&
    !CARD_WORDED_KINDS.some((kind) => kind === item.kind) &&
    typeof item.beforeValue === 'string' &&
    typeof item.afterValue === 'string';
  return {
    whatKey: whatKeyOf(item),
    count: item.targetCount,
    before: changed ? valueOf(item.kind, item.beforeValue as string, language) : null,
    after: changed ? valueOf(item.kind, item.afterValue as string, language) : null,
    originKey: ownValue(ORIGIN_KEYS, item.origin) ?? ORIGIN_FALLBACK_KEY,
    stateKey: stateKeyOf(item),
  };
}
