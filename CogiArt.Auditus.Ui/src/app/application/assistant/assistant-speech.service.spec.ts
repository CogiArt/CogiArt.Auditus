// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LanguageService } from '@cogiart/common/language';
import { SpeechOutput, SpeechOutputController, VoiceStatus } from '@cogiart/common/speech';
import { TranslateModule } from '@ngx-translate/core';
import { Subject } from 'rxjs';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { FakeAudioContext, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { FakeSpeechApi } from '../../testing/fake-speech-api.testing';
import { speechTesting } from '../../testing/speech.testing';
import { AssistantSpeechService } from './assistant-speech.service';
import { AssistantTurnService } from './assistant-turn.service';

const READY: VoiceStatus = { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' };
const SENTENCE_ONE = 'Das ist der erste ganze Satz. ';
const SENTENCE_TWO = 'Das ist der zweite ganze Satz. ';
const AUDIO = (): ArrayBuffer => new Uint8Array([1, 2, 3, 4]).buffer;

interface Call {
  readonly text: string;
  readonly language: UiLanguage;
  readonly answer: Subject<ArrayBuffer | null>;
}

describe('AssistantSpeechService', () => {
  let speech: AssistantSpeechService;
  let output: SpeechOutputController;
  let turns: AssistantTurnService;
  let language: WritableSignal<UiLanguage>;
  let calls: Call[];
  let statusAnswer: Subject<VoiceStatus>;
  let voiceStatusAsked: ReturnType<typeof vi.spyOn>;

  const settle = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
  };
  const enable = (status: VoiceStatus = READY): void => {
    speech.refresh();
    statusAnswer.next(status);
  };
  const say = async (...texts: string[]): Promise<void> => {
    turns.answerEvents.next({ kind: 'begin' });
    for (const text of texts) turns.answerEvents.next({ kind: 'text', text });
    await settle();
  };
  const play = async (call: Call): Promise<void> => {
    call.answer.next(AUDIO());
    await settle();
  };
  const context = (): FakeAudioContext => FakeAudioContext.instances[0];

  beforeEach(() => {
    vi.useFakeTimers();
    installAudio();
    calls = [];
    language = signal<UiLanguage>('de');
    statusAnswer = new Subject<VoiceStatus>();
    const api = new FakeSpeechApi();
    voiceStatusAsked = vi.spyOn(api, 'voiceStatus').mockImplementation(() => statusAnswer.asObservable());
    api.synthesize = (text: string, lang: UiLanguage) => {
      const answer = new Subject<ArrayBuffer | null>();
      calls.push({ text, language: lang, answer });
      return answer.asObservable();
    };
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), speechTesting(api), { provide: LanguageService, useValue: { language } }],
    });
    speech = TestBed.inject(AssistantSpeechService);
    output = TestBed.inject(SpeechOutputController);
    turns = TestBed.inject(AssistantTurnService);
  });

  afterEach(() => {
    speech.stop();
    removeAudio();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  describe('as a facade of the voice of CogiArt.Common', () => {
    it('shows the state of the one voice of the library, not a copy', () => {
      enable();

      expect(speech.status()).toEqual(READY);
      expect(speech.status()).toBe(output.status());
      expect(speech.enabled()).toBe(true);
      expect(speech.enabled()).toBe(output.enabled());
    });

    it('tells while the state of the voice is being asked', () => {
      speech.refresh();
      expect(speech.refreshing()).toBe(true);

      statusAnswer.next(READY);
      expect(speech.refreshing()).toBe(false);

      speech.refresh();
      statusAnswer.error(new Error('x'));
      expect(speech.refreshing()).toBe(false);
      expect(speech.status()).toBeNull();
    });

    it('forwards the answer events of the turn service to the voice', async () => {
      enable();
      const forwarded = vi.spyOn(output, 'answer');

      turns.answerEvents.next({ kind: 'begin' });
      turns.answerEvents.next({ kind: 'text', text: 'Hallo' });
      turns.answerEvents.next({ kind: 'end' });
      turns.answerEvents.next({ kind: 'cancel' });

      expect(forwarded.mock.calls.map(([event]) => event)).toEqual([{ kind: 'begin' }, { kind: 'text', text: 'Hallo' }, { kind: 'end' }, { kind: 'cancel' }]);
    });

    it('speaks an answer sentence by sentence in the page language once a question was prepared, and counts as an answer', async () => {
      enable();
      language.set('fr');
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'Und ein Rest');

      expect(calls.map((call) => [call.text, call.language])).toEqual([[SENTENCE_ONE.trim(), 'fr']]);
      await play(calls[0]);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(true);
    });

    it('speaks nothing before the first question: events without prepare are ignored', async () => {
      enable();
      await say(SENTENCE_ONE + 'Rest');

      expect(calls).toEqual([]);
    });

    it('stops at once on cancel and on the stop command, and closes the audio', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      await play(calls[0]);

      turns.answerEvents.next({ kind: 'cancel' });
      await settle();
      expect(speech.speaking()).toBe(false);
      expect(context().closed).toBe(true);

      speech.prepare();
      await say(SENTENCE_ONE + 'x');
      speech.stop();
      expect(speech.speaking()).toBe(false);
    });
  });

  describe('prepare', () => {
    it('opens the audio in the call itself, before any text', () => {
      enable();

      speech.prepare();

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
      expect(calls).toEqual([]);
    });

    it('opens no audio and asks for no speech while the switch is off or the voice is not ready', async () => {
      enable({ ...READY, spokenReplies: false });
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.enabled()).toBe(false);
      expect(FakeAudioContext.instances).toEqual([]);
      expect(calls).toEqual([]);
    });

    it.each([
      ['ModelsInstalling', 'speech.models.installing'],
      ['ModelsInstallRetrying', 'speech.models.retrying'],
    ])('gives the calm hint for %s, asks the voice again and speaks once the models are there', async (reason, key) => {
      enable({ ...READY, ready: false, reason });
      voiceStatusAsked.mockClear();
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.failureKey()).toBe(key);
      expect(speech.refreshing()).toBe(true);
      expect(voiceStatusAsked).toHaveBeenCalledTimes(1);
      expect(calls).toEqual([]);

      statusAnswer.next(READY);
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.failureKey()).toBeNull();
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim()]);
    });

    it('gives no hint while the models are installed when spoken replies are off', () => {
      enable({ ...READY, ready: false, reason: 'ModelsInstalling', spokenReplies: false });
      voiceStatusAsked.mockClear();

      speech.prepare();

      expect(speech.failureKey()).toBeNull();
      expect(speech.refreshing()).toBe(false);
      expect(voiceStatusAsked).not.toHaveBeenCalled();
    });

    it('stops the speech of an earlier answer and clears an old failure when the next question is prepared', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE + 'x');
      await play(calls[0]);

      speech.prepare();

      expect(FakeAudioContext.instances).toHaveLength(2);
      expect(FakeAudioContext.instances[0].closed).toBe(true);
      expect(speech.failureKey()).toBeNull();
    });
  });

  describe('speakGreeting', () => {
    const FIRST = 'Guten Morgen, schön dass du da bist.';
    const SECOND = 'Drei neue Notizen warten auf dich.';
    const GREETING = FIRST + ' ' + SECOND;

    it('speaks the greeting in the page language when the voice is ready and the switch is on, names it, and does not count as an answer', async () => {
      enable();

      speech.speakGreeting(GREETING);
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([[FIRST, 'de']]);
      await play(calls[0]);
      expect(speech.greetingSpoken()).toBe(true);
      expect(speech.explanationSpoken()).toBeNull();
      expect(speech.messageSpoken()).toBeNull();
      expect(speech.answering()).toBe(false);
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.speakGreeting(GREETING);

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
    });

    it('releases the audio when the last sentence was played, and no longer counts as the greeting', async () => {
      enable();
      speech.speakGreeting('Willkommen zurück.');
      await settle();
      await play(calls[0]);
      context().sources[0].onended?.();
      await settle();

      expect(context().closed).toBe(true);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('does nothing when %s', async (_name, status) => {
      enable(status);

      speech.speakGreeting(GREETING);
      await settle();

      expect(calls).toEqual([]);
      expect(FakeAudioContext.instances).toEqual([]);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('does nothing for a text of white space only', async () => {
      enable();

      speech.speakGreeting('   ');
      await settle();

      expect(calls).toEqual([]);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('goes on when an answer begins, ends on the stop command and when a question is prepared', async () => {
      enable();
      speech.speakGreeting(GREETING);
      await settle();

      turns.answerEvents.next({ kind: 'begin' });
      expect(speech.greetingSpoken()).toBe(true);

      speech.stop();
      expect(speech.greetingSpoken()).toBe(false);

      speech.speakGreeting(GREETING);
      await settle();
      speech.prepare();
      expect(speech.greetingSpoken()).toBe(false);
      expect(calls[1].answer.observed).toBe(false);
    });
  });

  describe('readExplanation', () => {
    const TEXT = 'Hier steht die ganze Erklärung der Seite.';

    it('reads the explanation even with the switch for spoken replies off, names its id, and is neither an answer nor the greeting', async () => {
      enable({ ...READY, spokenReplies: false });

      speech.readExplanation('dashboard', TEXT);
      await settle();
      await play(calls[0]);

      expect(calls.map((call) => [call.text, call.language])).toEqual([[TEXT, 'de']]);
      expect(speech.explanationSpoken()).toBe('dashboard');
      expect(speech.greetingSpoken()).toBe(false);
      expect(speech.messageSpoken()).toBeNull();
      expect(speech.answering()).toBe(false);
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.readExplanation('dashboard', TEXT);

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
    });

    it('does nothing when the voice is not ready or the text is white space only', async () => {
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled' });
      speech.readExplanation('dashboard', TEXT);
      enable();
      speech.readExplanation('dashboard', '   ');
      await settle();

      expect(calls).toEqual([]);
      expect(speech.explanationSpoken()).toBeNull();
    });

    it('hands over to the next explanation, goes on when an answer begins and ends on the stop command', async () => {
      enable();
      speech.readExplanation('dashboard', TEXT);
      await settle();
      speech.readExplanation('notes', TEXT);
      await settle();
      await play(calls[1]);

      expect(speech.explanationSpoken()).toBe('notes');
      turns.answerEvents.next({ kind: 'begin' });
      expect(speech.explanationSpoken()).toBe('notes');

      speech.stop();
      expect(speech.explanationSpoken()).toBeNull();
    });
  });

  describe('readMessage', () => {
    const TEXT = 'Das ist eine fertige Zeile des Verlaufs.';

    it('reads the text in the page language, names the message being read and is neither an answer nor the greeting', async () => {
      enable();
      language.set('it');

      speech.readMessage('line-3', TEXT);
      await settle();
      await play(calls[0]);

      expect(calls.map((call) => [call.text, call.language])).toEqual([[TEXT, 'it']]);
      expect(speech.messageSpoken()).toBe('line-3');
      expect(speech.explanationSpoken()).toBeNull();
      expect(speech.greetingSpoken()).toBe(false);
      expect(speech.answering()).toBe(false);
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.readMessage('line-3', TEXT);

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('does nothing when %s', async (_name, status) => {
      enable(status);

      speech.readMessage('line-3', TEXT);
      await settle();

      expect(calls).toEqual([]);
      expect(FakeAudioContext.instances).toEqual([]);
      expect(speech.messageSpoken()).toBeNull();
    });

    it('does nothing for a text of white space only', async () => {
      enable();

      speech.readMessage('line-3', '   ');
      await settle();

      expect(calls).toEqual([]);
      expect(speech.messageSpoken()).toBeNull();
    });

    it('hands over to another message and stops the first one', async () => {
      enable();
      speech.readMessage('line-3', TEXT);
      await settle();
      speech.readMessage('line-4', TEXT);
      await settle();
      await play(calls[1]);

      expect(speech.messageSpoken()).toBe('line-4');
      expect(calls[0].answer.observed).toBe(false);
    });

    it('ends on the stop command and when a question is prepared', async () => {
      enable();
      speech.readMessage('line-3', TEXT);
      await settle();
      await play(calls[0]);
      speech.stop();
      expect(speech.messageSpoken()).toBeNull();

      speech.readMessage('line-3', TEXT);
      await settle();
      await play(calls[1]);
      speech.prepare();
      expect(speech.messageSpoken()).toBeNull();
    });

    it('releases the audio when the last sentence was played, and no longer names the message', async () => {
      enable();
      speech.readMessage('line-3', TEXT);
      await settle();
      await play(calls[0]);
      context().sources[0].onended?.();
      await settle();

      expect(context().closed).toBe(true);
      expect(speech.messageSpoken()).toBeNull();
    });

    it('stops when an answer begins without a prepared question, so the two never run into one another', async () => {
      enable();
      speech.readMessage('line-3', TEXT);
      await settle();
      await play(calls[0]);
      expect(speech.messageSpoken()).toBe('line-3');

      turns.answerEvents.next({ kind: 'begin' });
      await settle();

      expect(speech.messageSpoken()).toBeNull();
      expect(speech.speaking()).toBe(false);
    });
  });

  describe('speakGreetingAutomatically', () => {
    const FIRST = 'Guten Morgen, schön dass du da bist.';
    const SECOND = 'Drei neue Notizen warten auf dich.';

    it('speaks the greeting without a click once the audio really runs, and does not count as an answer', async () => {
      enable();

      const started = speech.speakGreetingAutomatically(FIRST + ' ' + SECOND);
      await settle();

      expect(await started).toBe(true);
      expect(calls.map((call) => call.text)).toEqual([FIRST]);
      expect(speech.greetingSpoken()).toBe(true);
      expect(speech.answering()).toBe(false);
      expect(context().state).toBe('running');
    });

    it('gives up at once and closes the audio when the browser keeps it suspended, and does not wait for a later gesture', async () => {
      enable();
      FakeAudioContext.staySuspended = true;

      const started = await speech.speakGreetingAutomatically(FIRST);
      await settle();

      expect(started).toBe(false);
      expect(calls).toEqual([]);
      expect(context().closed).toBe(true);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('gives up when the browser does not resume the audio in time, and speaks nothing later when it resumes after all', async () => {
      enable();
      FakeAudioContext.resumeHangs = true;

      const started = speech.speakGreetingAutomatically(FIRST);
      await vi.advanceTimersByTimeAsync(SpeechOutput.AUDIO_RESUME_WAIT_MS);

      expect(await started).toBe(false);
      expect(context().closed).toBe(true);
      await vi.advanceTimersByTimeAsync(60_000);
      expect(calls).toEqual([]);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('opens no audio when %s', async (_name, status) => {
      enable(status);

      expect(await speech.speakGreetingAutomatically(FIRST)).toBe(false);

      expect(FakeAudioContext.instances).toEqual([]);
      expect(calls).toEqual([]);
    });

    it('speaks nothing when the speech was stopped while the audio was still opening', async () => {
      enable();

      const started = speech.speakGreetingAutomatically(FIRST);
      speech.stop();

      expect(await started).toBe(false);
      await settle();
      expect(calls).toEqual([]);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('leaves nothing open for a text of white space only', async () => {
      enable();

      expect(await speech.speakGreetingAutomatically('   ')).toBe(false);

      expect(context().closed).toBe(true);
    });
  });

  describe('sample', () => {
    it('speaks one fixed sentence in the page language when the voice is ready, even with the switch off, and releases the audio', async () => {
      enable({ ...READY, spokenReplies: false });
      language.set('it');

      speech.sample('Ciao, questa è la prova.');
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([['Ciao, questa è la prova.', 'it']]);
      await play(calls[0]);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(false);
      context().sources[0].onended?.();
      await settle();
      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it('does nothing when the voice is not ready', async () => {
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled' });

      speech.sample('Hallo');
      await settle();

      expect(calls).toEqual([]);
      expect(FakeAudioContext.instances).toEqual([]);
    });

    it('shows the translated failure when the sample fails', async () => {
      enable();
      speech.sample('Hallo');
      await settle();
      const body = Uint8Array.from([...'{"kind":"VoiceNotInstalled"}'].map((character) => character.charCodeAt(0))).buffer;
      calls[0].answer.error(new HttpErrorResponse({ status: 409, error: body }));
      await settle();

      expect(speech.failureKey()).toBe('speech.voice-error.voice-not-installed');
    });
  });
});