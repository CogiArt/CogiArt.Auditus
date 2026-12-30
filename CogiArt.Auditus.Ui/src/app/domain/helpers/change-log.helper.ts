// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Words one entry of the action log for the owner: what was changed, the value before and after, from where, and how it ended. A kind,
 * origin or outcome this build does not know gets a neutral wording. An entry that changed nothing shows no values, only how it ended.
 * A pass and work on notes are told in the past only when the entry says it was carried out; every other one, and a note entry that
 * names no direction or no note, only names the thing, and its outcome says the rest.
 * @param item - The entry as the server sends it
 * @param language - UI language for numbers and language names
 */
import { AssistantActionKind } from '../models/assistant/assistant-action-kind.type';
import { AssistantActionLogItem } from '../models/assistant/assistant-action-log-item.interface';
import { ChangeLogEntry } from '../models/assistant/change-log-entry.interface';
import { ChangeLogValue } from '../models/assistant/change-log-value.type';
import { actionStateKey, stateOfOutcome } from './assistant-action.helper';
import { formatCount } from './number-format.helper';

const KINDS_WITHOUT_VALUES: readonly AssistantActionKind[] = ['FetchNow', 'NotesDone', 'NotesKeptOpen'];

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

const THING_WHAT_KEYS: Readonly<Record<string, string>> = {
  FetchNow: 'settings.changes.what.fetch',
  NotesDone: 'settings.changes.what.notes-done',
  NotesKeptOpen: 'settings.changes.what.notes-kept-open',
};

const FETCH_STARTED_KEY = 'settings.changes.what.fetch-started';

/** Per kind and value: the key for one note and the key for several. */
const NOTES_TOLD_KEYS: Readonly<Record<string, readonly [string, string]>> = {
  'NotesDone:true': ['settings.changes.what.notes-marked-done-one', 'settings.changes.what.notes-marked-done'],
  'NotesDone:false': ['settings.changes.what.notes-reopened-one', 'settings.changes.what.notes-reopened'],
  'NotesKeptOpen:true': ['settings.changes.what.notes-now-kept-open-one', 'settings.changes.what.notes-now-kept-open'],
  'NotesKeptOpen:false': ['settings.changes.what.notes-released-one', 'settings.changes.what.notes-released'],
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

function toldKeyOf(item: AssistantActionLogItem): string | null {
  if (item.outcome !== 'Executed') return null;
  if (item.kind === 'FetchNow') return FETCH_STARTED_KEY;
  const key = `${item.kind}:${item.afterValue}`;
  if (item.targetCount <= 0 || !Object.hasOwn(NOTES_TOLD_KEYS, key)) return null;
  const [one, several] = NOTES_TOLD_KEYS[key];
  return item.targetCount === 1 ? one : several;
}

function whatKeyOf(item: AssistantActionLogItem): string {
  const thing = ownValue(THING_WHAT_KEYS, item.kind);
  if (thing) return toldKeyOf(item) ?? thing;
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
    !KINDS_WITHOUT_VALUES.some((kind) => kind === item.kind) &&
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
