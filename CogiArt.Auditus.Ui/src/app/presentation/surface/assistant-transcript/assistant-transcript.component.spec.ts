// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { VoiceStatus } from '@cogiart/common/speech';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { TranslateService } from '@ngx-translate/core';
import { throwError } from 'rxjs';
import libraryBarTexts from '../../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/bar/i18n/en.json';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { WAIT } from '../../../application/polling/wait.token';
import { LanguageService } from '@cogiart/common/language';
import { formatTimestamp } from '../../../domain/helpers/date-format.helper';
import { AssistantActionCard } from '../../../domain/models/assistant/assistant-action-card.interface';
import { StartGreetingAnswer } from '../../../domain/models/assistant/start-greeting-answer.interface';
import { AssistantErrorCode } from '../../../domain/models/assistant/assistant-error-code.type';
import { settle, textOf } from '../../../testing/dom.testing';
import { installAudio, removeAudio } from '../../../testing/fake-audio.testing';
import { FakeSpeechApi } from '../../../testing/fake-speech-api.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { speechTesting } from '../../../testing/speech.testing';
import { startGreetingOf } from '../../../testing/start-greeting.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantTranscriptComponent } from './assistant-transcript.component';

const HISTORY_URL = '/api/assistant/history';
const RETENTION_URL = '/api/assistant/history/retention';
const LINE_UTC = '2026-12-09T08:30:00Z';
const ERROR_TEXTS: Readonly<Record<AssistantErrorCode, string>> = {
  NoModel: 'No AI model is set as the default. Choose one in the AI settings.',
  BudgetUsedUp: 'The daily token limit would be exceeded. Raise it in the AI settings or try again tomorrow.',
  TurnRunning: 'Another question is still being answered. Wait a moment and try again.',
  ProviderFailed: 'The AI provider did not answer (error or time limit). Try again.',
  ProviderRateLimited: 'The AI provider is busy right now. Try again in a moment.',
  TooManyRounds: 'The assistant would have needed too many steps. Ask a more specific question.',
  InvalidRequest: 'The question was not accepted. A question must not be empty and may have at most 2000 characters.',
  PseudonymRefused: 'Nothing was sent: a name or number that should have been masked was found in the request.',
  Internal: 'Something went wrong in Auditus. Try again.',
  Unreachable: 'Auditus cannot be reached, or the connection broke. Try again.',
  SessionEnded: 'Your session has ended. Sign in again.',
};

describe('AssistantTranscriptComponent', () => {
  let fixture: ComponentFixture<AssistantTranscriptComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let turns: AssistantTurnService;
  let api: FakeSpeechApi;

  const setVoice = (status: VoiceStatus): void => {
    api.voiceValue = status;
    TestBed.inject(AssistantSpeechService).refresh();
  };

  const open = async (): Promise<void> => {
    api = new FakeSpeechApi();
    TestBed.configureTestingModule({
      imports: [AssistantTranscriptComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        speechTesting(api),
        { provide: WAIT, useValue: new ManualWait().wait },
      ],
    });
    useEnglish();
    // In the app the library's texts are merged under Auditus' own (kcTranslateLoader).
    TestBed.inject(TranslateService).setTranslation('en', libraryBarTexts, true);
    http = TestBed.inject(HttpTestingController);
    turns = TestBed.inject(AssistantTurnService);
    fixture = TestBed.createComponent(AssistantTranscriptComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const clearButton = (): HTMLButtonElement => host.querySelector('.kc-panel-new') as HTMLButtonElement;
  const mockConfirm = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { modalOpen, configure };
  };

  afterEach(() => {
    http.verify();
    removeAudio();
  });

  it('shows the lines as plain text and never as HTML', async () => {
    await open();
    turns.messages.set([
      { key: '1', role: 'User', createdUtc: LINE_UTC, content: '<img src=x onerror=alert(1)> Who is <b>Anna</b>?' },
      { key: '2', role: 'Assistant', createdUtc: LINE_UTC, content: 'Line one\n<script>alert(2)</script>' },
    ]);
    await settle(fixture);

    const lines = Array.from(host.querySelectorAll('.line-text')).map((element) => element.textContent);
    expect(lines).toEqual(['<img src=x onerror=alert(1)> Who is <b>Anna</b>?', 'Line one\n<script>alert(2)</script>']);
    expect(host.querySelector('.transcript-body img, .transcript-body b, .transcript-body script')).toBeNull();
    expect(Array.from(host.querySelectorAll('.kc-chat-role')).map((element) => textOf(element))).toEqual(['You', 'Assistant']);
  });

  it('never changes what an answer says: stars, signs, comparison, list numbers and file names stay', async () => {
    await open();
    const answers = ['5*3*2 = 30', '- 250.00 CHF\n+ 100.00 CHF', '> 100 CHF', '3. drei\n7. sieben\n9. neun', 'file[1](v2).txt'];
    turns.messages.set(answers.map((content, index) => ({ key: `${index}`, role: 'Assistant' as const, createdUtc: LINE_UTC, content })));
    await settle(fixture);

    const [product, amounts, comparison, numbered, file] = Array.from(host.querySelectorAll('.line-text'));
    expect(product.textContent).toBe('5*3*2 = 30');
    expect(Array.from(amounts.querySelectorAll('li, p')).map((element) => element.textContent)).toEqual(['- 250.00 CHF', '+ 100.00 CHF']);
    expect(comparison.textContent).toBe('> 100 CHF');
    expect(Array.from(numbered.querySelectorAll('li')).map((element) => element.textContent)).toEqual(['3. drei', '7. sieben', '9. neun']);
    expect(file.textContent).toBe('file[1](v2).txt');
    expect(host.querySelector('.transcript-body em, .transcript-body a')).toBeNull();
  });

  it('shows the Markdown of an answer formatted, and the line of the owner exactly as typed', async () => {
    await open();
    turns.messages.set([
      { key: '1', role: 'User', createdUtc: LINE_UTC, content: '**Was** macht Auditus?\n- eins' },
      { key: '2', role: 'Assistant', createdUtc: LINE_UTC, content: '**Auditus macht** Notizen:\n\n- aus Mails\n- aus [Chats](javascript:alert(x))' },
    ]);
    await settle(fixture);

    const [own, answer] = Array.from(host.querySelectorAll('.line-text'));
    expect(own.textContent).toBe('**Was** macht Auditus?\n- eins');
    expect(own.children).toHaveLength(0);
    expect(answer.textContent).toBe('Auditus macht Notizen:aus Mailsaus Chats (javascript:alert(x))');
    expect(Array.from(answer.querySelectorAll('strong')).map((element) => element.textContent)).toEqual(['Auditus macht']);
    expect(Array.from(answer.querySelectorAll('ul > li')).map((element) => element.textContent)).toEqual(['aus Mails', 'aus Chats (javascript:alert(x))']);
    expect(host.querySelector('.transcript-body a, .transcript-body [href]')).toBeNull();
  });

  it('hands the answer with its Markdown to the speaker, which leaves the markers to the voice route', async () => {
    await open();
    setVoice({ ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' });
    const readMessage = vi.spyOn(TestBed.inject(AssistantSpeechService), 'readMessage').mockImplementation(() => undefined);
    turns.messages.set([{ key: '2', role: 'Assistant', createdUtc: LINE_UTC, content: '**Fett** und\n- Punkt' }]);
    await settle(fixture);

    (host.querySelector('button.message-speak') as HTMLButtonElement).click();

    expect(readMessage).toHaveBeenCalledWith('2', '**Fett** und\n- Punkt');
  });

  it('shows the small no-lookup icon with its tooltip text only on an answer marked without lookup', async () => {
    await open();
    turns.messages.set([
      { key: '1', role: 'User', createdUtc: LINE_UTC, content: 'How many notes?' },
      { key: '2', role: 'Assistant', createdUtc: LINE_UTC, content: 'You have 12 notes.', withoutLookup: true },
      { key: '3', role: 'Assistant', createdUtc: LINE_UTC, content: 'You have 3 notes.' },
    ]);
    await settle(fixture);

    const icons = host.querySelectorAll('.without-lookup');
    expect(icons.length).toBe(1);
    expect(icons[0].closest('.line')?.querySelector('.line-text')?.textContent).toBe('You have 12 notes.');
    expect(icons[0].getAttribute('aria-label')).toBe('Answered without looking anything up: the numbers in it were not checked against your data.');
    expect(icons[0].getAttribute('tabindex')).toBe('0');
  });

  describe('the speaker icon below an answer', () => {
    const READY_VOICE: VoiceStatus = { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' };
    const thread = async (): Promise<void> => {
      await open();
      setVoice(READY_VOICE);
      turns.messages.set([
        { key: '1', role: 'User', createdUtc: LINE_UTC, content: 'How many notes?' },
        { key: '2', role: 'Assistant', createdUtc: LINE_UTC, content: 'You have 12 notes.', withoutLookup: true },
        { key: '3', role: 'Assistant', createdUtc: LINE_UTC, content: 'You have 3 mails.' },
      ]);
      await settle(fixture);
    };
    const speakers = (): HTMLButtonElement[] => Array.from(host.querySelectorAll('button.message-speak'));

    it('sits below each answer bubble in the action row, and not on the line of the owner', async () => {
      await thread();

      expect(speakers().length).toBe(2);
      expect(speakers().map((button) => button.closest('.line')?.querySelector('.line-text')?.textContent)).toEqual(['You have 12 notes.', 'You have 3 mails.']);
      expect(speakers().every((button) => button.closest('.kc-chat-actions') !== null)).toBe(true);
      expect(host.querySelector('.line-user .message-speak')).toBeNull();
    });

    it('comes before the info icon in the same row', async () => {
      await thread();

      const row = host.querySelector('.without-lookup')!.parentElement as HTMLElement;
      expect(Array.from(row.children).map((child) => child.tagName.toLowerCase())).toEqual(['app-assistant-message-speak', 'span']);
    });

    it('reads the line it belongs to on a click', async () => {
      await thread();
      const readMessage = vi.spyOn(TestBed.inject(AssistantSpeechService), 'readMessage').mockImplementation(() => undefined);

      speakers()[1].click();

      expect(readMessage).toHaveBeenCalledExactlyOnceWith('3', 'You have 3 mails.');
    });

    it('is not shown while the voice is not ready or spoken replies are off, and leaves no empty action row', async () => {
      await thread();
      setVoice({ ...READY_VOICE, spokenReplies: false });
      await settle(fixture);

      expect(speakers()).toEqual([]);
      expect(Array.from(host.querySelectorAll('.kc-chat-actions')).filter((row) => row.childElementCount > 0).length).toBe(1);

      setVoice({ ...READY_VOICE, ready: false, reason: 'VoiceNotInstalled' });
      await settle(fixture);
      expect(speakers()).toEqual([]);
    });

    it('is not shown while a turn runs, so an answer that is still coming has none', async () => {
      await thread();
      turns.running.set(true);
      await settle(fixture);

      expect(speakers()).toEqual([]);

      turns.running.set(false);
      await settle(fixture);
      expect(speakers().length).toBe(2);
    });

    it('is not shown on an action card or an empty line', async () => {
      await open();
      setVoice(READY_VOICE);
      const card: AssistantActionCard = {
        pendingId: 'p1',
        logId: null,
        kind: 'DailyTokenLimit',
        state: 'pending',
        count: 0,
        notes: [],
        value: '0',
        before: '40000',
        canUndo: false,
      };
      turns.messages.set([
        { key: '5', role: 'Assistant', createdUtc: LINE_UTC, content: '   ' },
        { key: '6', role: 'Assistant', createdUtc: LINE_UTC, content: 'Set the limit?', action: card },
      ]);
      await settle(fixture);

      expect(host.querySelectorAll('.line').length).toBe(2);
      expect(speakers()).toEqual([]);
    });
  });

  it('shows a hint instead of lines while there is no thread, and not while an answer is coming', async () => {
    await open();
    expect(textOf(host.querySelector('.empty'))).toContain('No conversation yet');

    turns.running.set(true);
    await settle(fixture);
    expect(host.querySelector('.empty')).toBeNull();
  });

  it('shows the running hint, with the translated label of the skill that runs', async () => {
    await open();
    turns.running.set(true);
    await settle(fixture);
    expect(textOf(host.querySelector('#assistant-running'))).toBe('The assistant is answering …');

    turns.currentSkill.set('get_token_budget');
    await settle(fixture);
    expect(textOf(host.querySelector('#assistant-running'))).toBe('Checking the token budget …');

    turns.currentSkill.set('something_new');
    await settle(fixture);
    expect(textOf(host.querySelector('#assistant-running'))).toBe('Working on it …');
  });

  it.each(Object.entries(ERROR_TEXTS))('shows the text of the error code %s, in words and not as a key or a code', async (code, text) => {
    await open();
    turns.errorCode.set(code as AssistantErrorCode);
    await settle(fixture);

    expect(textOf(host.querySelector('#assistant-error'))).toBe(text);
  });

  it('shows a failed spoken reply in words, and nothing while there is none', async () => {
    installAudio();
    await open();
    expect(host.querySelector('#assistant-speech-error')).toBeNull();

    setVoice({ ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' });
    const busy = new TextEncoder().encode('{"kind":"Busy"}').buffer;
    api.synthesize = () => throwError(() => new HttpErrorResponse({ status: 429, error: busy }));
    TestBed.inject(AssistantSpeechService).sample('Hello');
    await settle(fixture);

    expect(textOf(host.querySelector('#assistant-speech-error'))).toBe('Speech output is busy right now. Ask again if you want to hear the answer.');
  });

  it('shows why the spoken reply of the bar window failed', async () => {
    await open();

    turns.speechFailureKey.set('bar.sign-in-needed');
    await settle(fixture);

    expect(textOf(host.querySelector('#assistant-speech-error'))).toBe('Sign in to Auditus to ask.');
  });

  it('has icon commands with a label and no text, the delete one in the danger tone', async () => {
    await open();
    turns.messages.set([{ key: '1', role: 'User', createdUtc: LINE_UTC, content: 'Hi' }]);
    await settle(fixture);

    const buttons = Array.from(host.querySelectorAll('button'));
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual(['Delete conversation', 'Close']);
    expect(buttons.map((button) => button.getAttribute('title'))).toEqual(['Delete conversation', 'Close']);
    expect(buttons.map((button) => textOf(button))).toEqual(['', '']);
    expect(clearButton().classList.contains('tone-danger')).toBe(true);
  });

  it('has the head of the shared panel: the ear and the name of Auditus, no list of all conversations on its own page', async () => {
    await open();

    expect(host.querySelector('.kc-panel-role-icon kc-icon-ear')).not.toBeNull();
    expect(textOf(host.querySelector('.kc-panel-role-name'))).toBe('Auditus');
    expect(host.querySelector('.kc-panel-all')).toBeNull();
    expect(host.querySelector('kc-panel-frame.kc-panel-fill')).toBeNull();
  });

  it('leaves the closing to the place that shows it', async () => {
    await open();
    const closed = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);

    (host.querySelector('.kc-panel-close') as HTMLButtonElement).click();

    expect(closed).toHaveBeenCalledOnce();
  });

  describe('delete conversation', () => {
    const withThread = async (): Promise<void> => {
      await open();
      turns.messages.set([{ key: '1', role: 'User', createdUtc: LINE_UTC, content: 'Hi' }]);
      await settle(fixture);
    };
    const askToClear = async (days: number | null = 92): Promise<void> => {
      clearButton().click();
      http.expectOne({ method: 'GET', url: RETENTION_URL }).flush({ days });
      await settle(fixture);
    };
    const answerConfirm = async (): Promise<void> => {
      await settle(fixture);
      await Promise.resolve();
      await settle(fixture);
    };

    it('is off while there is nothing to delete and while a turn runs', async () => {
      await open();
      expect(clearButton().disabled).toBe(true);

      turns.messages.set([{ key: '1', role: 'User', createdUtc: LINE_UTC, content: 'Hi' }]);
      await settle(fixture);
      expect(clearButton().disabled).toBe(false);

      turns.running.set(true);
      await settle(fixture);
      expect(clearButton().disabled).toBe(true);
    });

    it('asks first and sends nothing before the answer', async () => {
      await withThread();
      const { modalOpen, configure } = mockConfirm(new Promise(() => undefined));

      await askToClear(30);

      expect(modalOpen).toHaveBeenCalledTimes(1);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'assistant.clear.title',
        message: 'The whole conversation with the assistant (each message is kept for 30 days) is deleted. This cannot be undone. Your notes are not touched.',
        confirmKey: 'assistant.clear.confirm',
      });
      http.expectNone({ method: 'DELETE', url: HISTORY_URL });
      expect(turns.messages().length).toBe(1);
    });

    it.each([
      ['is not known', { days: null }, 200],
      ['cannot be asked', 'no answer', 500],
    ])('names no number of days while the time %s', async (_case, body, status) => {
      await withThread();
      const { configure } = mockConfirm(new Promise(() => undefined));

      clearButton().click();
      clearButton().click();
      http.expectOne({ method: 'GET', url: RETENTION_URL }).flush(body, { status, statusText: 'Answer' });
      await settle(fixture);

      expect(configure).toHaveBeenCalledTimes(1);
      expect(configure.mock.calls[0][0].message).toBe(
        'The whole conversation with the assistant is deleted. This cannot be undone. Your notes are not touched.',
      );
    });

    it('calls DELETE after the confirmation and empties the thread', async () => {
      await withThread();
      mockConfirm(Promise.resolve(true));

      await askToClear();
      await answerConfirm();
      http.expectOne({ method: 'DELETE', url: HISTORY_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);

      expect(turns.messages()).toEqual([]);
    });

    it('sends nothing when the question is dismissed', async () => {
      await withThread();
      mockConfirm(Promise.reject(new Error('dismissed')));

      await askToClear();
      await answerConfirm();

      http.expectNone({ method: 'DELETE', url: HISTORY_URL });
      expect(turns.messages().length).toBe(1);
    });
  });

  describe('the start greeting', () => {
    const greet = async (answer: StartGreetingAnswer): Promise<void> => {
      TestBed.inject(StartGreetingService).start();
      http.expectOne({ method: 'POST', url: '/api/assistant/welcome' }).flush(answer);
      await settle(fixture);
    };
    const greetingLine = (): HTMLElement | null => host.querySelector('#assistant-greeting-line');

    afterEach(() => globalThis.localStorage.clear());

    it('shows no line and the empty hint while there is no greeting', async () => {
      await open();

      expect(greetingLine()).toBeNull();
      expect(host.querySelector('.empty')).not.toBeNull();
    });

    it('shows the greeting as the first line, before the thread, and no longer the empty hint', async () => {
      await open();
      turns.messages.set([{ key: '1', role: 'User', createdUtc: LINE_UTC, content: 'Question' }]);
      await greet(startGreetingOf({ kind: 'Short' }));

      const lines = Array.from(host.querySelectorAll('.line')).map((line) => textOf(line.querySelector('.line-text')));
      expect(lines).toEqual(['Welcome back.', 'Question']);
      expect(host.querySelector('.empty')).toBeNull();
    });

    it('shows markup of the model as literal text: no element, no link', async () => {
      await open();
      const markup = '<b>x</b><a href="https://example.com">y</a><img src=x onerror=alert(1)>';
      await greet(startGreetingOf({ source: 'Model', text: markup }));

      expect(greetingLine()?.querySelector('.line-text')?.textContent).toBe(markup);
      expect(greetingLine()?.querySelector('b, a, img, script')).toBeNull();
    });

    it('is not a line of the thread: the thread stays empty and cannot be deleted for it', async () => {
      await open();
      await greet(startGreetingOf({ kind: 'Short' }));

      expect(turns.messages()).toEqual([]);
      expect(clearButton().disabled).toBe(true);
    });
  });

  describe('the chat bubbles', () => {
    const card: AssistantActionCard = {
      pendingId: 'p1',
      logId: null,
      kind: 'DailyTokenLimit',
      state: 'pending',
      count: 0,
      notes: [],
      value: '0',
      before: '40000',
      canUndo: false,
    };
    const lineAt = (index: number): HTMLElement => host.querySelectorAll<HTMLElement>('#assistant-log .line')[index];
    const avatarIcon = (line: HTMLElement): string | null => {
      const symbol = line.querySelector('.kc-chat-avatar kc-icon-ear, .kc-chat-avatar svg[data-icon]');
      return symbol?.getAttribute('data-icon') ?? symbol?.tagName.toLowerCase() ?? null;
    };

    afterEach(() => globalThis.localStorage.clear());

    beforeEach(async () => {
      await open();
      turns.messages.set([
        { key: '1', role: 'User', createdUtc: LINE_UTC, content: 'How many notes?' },
        { key: '2', role: 'Assistant', createdUtc: LINE_UTC, content: 'You have 12 notes.', withoutLookup: true },
        { key: '3', role: 'Assistant', createdUtc: LINE_UTC, content: '', action: card },
      ]);
      await settle(fixture);
    });

    it('puts the owner on the end side with the person avatar and the assistant on the start side with the ear of Auditus', () => {
      expect(lineAt(0).classList.contains('line-user')).toBe(true);
      expect(lineAt(0).classList.contains('line-assistant')).toBe(false);
      expect(avatarIcon(lineAt(0))).toBe('user');
      expect(lineAt(1).classList.contains('line-assistant')).toBe(true);
      expect(lineAt(1).classList.contains('line-user')).toBe(false);
      expect(avatarIcon(lineAt(1))).toBe('kc-icon-ear');
      expect(lineAt(0).querySelector('.kc-chat-avatar')?.getAttribute('aria-hidden')).toBe('true');
    });

    it('keeps the role for screen readers as hidden text instead of a visible label', () => {
      const roles = Array.from(host.querySelectorAll('.kc-chat-role'));

      expect(roles.map((role) => textOf(role))).toEqual(['You', 'Assistant', 'Assistant']);
      expect(roles.every((role) => role.classList.contains('sr-only'))).toBe(true);
    });

    it('shows the date and time of each line in the UI language inside its bubble', () => {
      const time = lineAt(0).querySelector('.kc-chat-bubble time');

      expect(time?.getAttribute('datetime')).toBe(LINE_UTC);
      expect(textOf(time)).toBe(formatTimestamp(LINE_UTC, TestBed.inject(LanguageService).language()));
      expect(lineAt(1).querySelector('.kc-chat-bubble time')).not.toBeNull();
    });

    it('puts the no-lookup icon below the bubble, not inside it', () => {
      const hint = lineAt(1).querySelector('.without-lookup');

      expect(hint?.closest('.kc-chat-actions')).not.toBeNull();
      expect(hint?.closest('.kc-chat-bubble')).toBeNull();
      expect(lineAt(0).querySelector('.kc-chat-actions')!.childElementCount).toBe(0);
    });

    it('shows an action card without a bubble, on the assistant side and with its time', () => {
      const line = lineAt(2);

      expect(line.querySelector('app-assistant-action-card')).not.toBeNull();
      expect(line.querySelector('.kc-chat-bubble')).toBeNull();
      expect(avatarIcon(line)).toBe('kc-icon-ear');
      expect(line.querySelector('time')?.getAttribute('datetime')).toBe(LINE_UTC);
    });

    it('shows the start greeting as an assistant bubble with its time and the speaker below it', async () => {
      TestBed.inject(StartGreetingService).start();
      http.expectOne({ method: 'POST', url: '/api/assistant/welcome' }).flush(startGreetingOf({ kind: 'Short' }));
      await settle(fixture);
      const greetingLine = host.querySelector('#assistant-greeting-line') as HTMLElement;
      const shownUtc = TestBed.inject(StartGreetingService).shownUtc();

      expect(avatarIcon(greetingLine)).toBe('kc-icon-ear');
      expect(greetingLine.classList.contains('line-assistant')).toBe(true);
      expect(greetingLine.querySelector('.kc-chat-bubble time')?.getAttribute('datetime')).toBe(shownUtc);
      expect(greetingLine.querySelector('.kc-chat-actions app-assistant-greeting-speak')).not.toBeNull();
      expect(greetingLine.querySelector('.kc-chat-bubble app-assistant-greeting-speak')).toBeNull();
    });
  });
});
