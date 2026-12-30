// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AssistantActionLogItem } from '../models/assistant/assistant-action-log-item.interface';
import { changeLogEntryOf } from './change-log.helper';

const ITEM: AssistantActionLogItem = {
  id: '1',
  createdUtc: '2026-12-05T08:00:00Z',
  kind: 'AutomaticReading',
  origin: 'SettingsPage',
  outcome: 'Executed',
  targetCount: 0,
  beforeValue: 'true',
  afterValue: 'false',
  undone: false,
};

const entryOf = (change: Partial<AssistantActionLogItem>) => changeLogEntryOf({ ...ITEM, ...change }, 'en');

describe('changeLogEntryOf', () => {
  it.each([
    ['SpokenReplies', 'profile.changes.what.spoken-replies'],
    ['AutomaticReading', 'profile.changes.what.automatic-reading'],
    ['BriefingSentence', 'profile.changes.what.briefing-sentence'],
  ])('words %s with on and off', (kind, what) => {
    const entry = entryOf({ kind });

    expect(entry.whatKey).toBe(what);
    expect(entry.before).toEqual({ key: 'profile.changes.value.on' });
    expect(entry.after).toEqual({ key: 'profile.changes.value.off' });
  });

  it('says AI off for a daily limit of 0 and writes another limit as a number', () => {
    const entry = entryOf({ kind: 'DailyTokenLimit', beforeValue: '150000', afterValue: '0' });

    expect(entry.before).toEqual({ text: '150,000' });
    expect(entry.after).toEqual({ key: 'profile.changes.value.ai-off' });
  });

  it('names the unit of the reading interval and of the briefing pause', () => {
    expect(entryOf({ kind: 'ReadingInterval', afterValue: '60' }).after).toEqual({
      key: 'profile.changes.value.minutes',
      params: { count: '60' },
    });
    expect(entryOf({ kind: 'BriefingPause', afterValue: '8' }).after).toEqual({
      key: 'profile.changes.value.hours',
      params: { count: '8' },
    });
  });

  it.each(['NoteLanguage', 'NotificationLanguage'])('names the language of %s in the language of the page', (kind) => {
    expect(entryOf({ kind, beforeValue: 'de', afterValue: 'fr' }).after).toEqual({ text: 'French' });
  });

  it('keeps a language code the browser cannot name', () => {
    expect(entryOf({ kind: 'NoteLanguage', afterValue: '!!' }).after).toEqual({ text: '!!' });
  });

  it('names a reply voice and keeps an unknown voice as it is', () => {
    expect(entryOf({ kind: 'ReplyVoice', afterValue: 'supertonic:M2' }).after).toEqual({ key: 'settings.speech.voice-m2' });
    expect(entryOf({ kind: 'ReplyVoice', afterValue: 'other:X' }).after).toEqual({ text: 'other:X' });
  });

  it.each([
    ['FetchNow', null, 'assistant.action.text.fetch-now'],
    ['NotesDone', 'true', 'assistant.action.text.notes-done'],
    ['NotesKeptOpen', 'false', 'assistant.action.text.notes-not-kept-open'],
  ])('words %s as its card does, without values', (kind, afterValue, what) => {
    const entry = entryOf({ kind, afterValue, targetCount: 3 });

    expect(entry.whatKey).toBe(what);
    expect(entry.count).toBe(3);
    expect(entry.before).toBeNull();
    expect(entry.after).toBeNull();
  });

  it.each([
    ['SettingsPage', 'profile.changes.origin.settings-page'],
    ['Direct', 'profile.changes.origin.direct'],
    ['ConfirmIcon', 'profile.changes.origin.confirm-icon'],
    ['ConfirmMessage', 'profile.changes.origin.confirm-message'],
    ['Undo', 'profile.changes.origin.undo'],
    ['SomethingNew', 'profile.changes.origin.unknown'],
    ['toString', 'profile.changes.origin.unknown'],
  ])('says from where for %s', (origin, key) => {
    expect(entryOf({ origin }).originKey).toBe(key);
  });

  it('takes an unknown kind and shows its values as they are', () => {
    const entry = entryOf({ kind: 'SomethingNew', beforeValue: 'a', afterValue: 'b' });

    expect(entry.whatKey).toBe('profile.changes.what.unknown');
    expect(entry.before).toEqual({ text: 'a' });
    expect(entry.after).toEqual({ text: 'b' });
  });

  it('takes a kind, origin and outcome sent as numbers', () => {
    const odd = 99 as unknown as string;
    const entry = entryOf({ kind: odd, origin: odd, outcome: odd });

    expect(entry.whatKey).toBe('profile.changes.what.unknown');
    expect(entry.originKey).toBe('profile.changes.origin.unknown');
    expect(entry.stateKey).toBe('profile.changes.outcome-unknown');
  });

  it.each([
    ['NothingToChange', 'assistant.action.state.unchanged'],
    ['TargetGone', 'assistant.action.state.target-gone'],
    ['Refused', 'assistant.action.state.refused'],
    ['Failed', 'assistant.action.state.failed'],
    ['ChangedMeanwhile', 'assistant.action.state.changed-meanwhile'],
    ['SomethingNew', 'profile.changes.outcome-unknown'],
  ])('shows no change for the outcome %s, only how it ended', (outcome, stateKey) => {
    const entry = entryOf({ outcome });

    expect(entry.stateKey).toBe(stateKey);
    expect(entry.before).toBeNull();
    expect(entry.after).toBeNull();
  });

  it('says when a change was undone', () => {
    expect(entryOf({ undone: true }).stateKey).toBe('assistant.action.state.undone');
    expect(entryOf({}).stateKey).toBeNull();
  });
});
