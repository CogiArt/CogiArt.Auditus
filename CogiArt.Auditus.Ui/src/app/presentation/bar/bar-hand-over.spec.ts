// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { answerOwnAi } from '../../testing/shared-ai.testing';
import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Injector, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { KC_HANDOVER_ID, KcBarComponent, KcBarFieldDirective, KcBarOrigin } from '@cogiart/common/bar';
import { beforeInput, inputEvent, pasteEvent } from '@cogiart/common/bar/testing/input-events.testing';
import { KcKeepPageService, KcShellBridgeService } from '@cogiart/common/core';
import { SpeechInputController } from '@cogiart/common/speech/input/speech-input.controller';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { MicrophoneAccessService } from '@cogiart/common/speech/media/microphone-access.service';
import { MicrophoneProbe } from '@cogiart/common/speech/shared/microphone-probe.type';
import { FakeShell, fakeShell } from '@cogiart/common/testing/fake-shell.testing';
import { AssistantSpeechService } from '../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../application/assistant/assistant-turn.service';
import { SessionExpiryService } from '../../application/session/session-expiry.service';
import { SessionService } from '../../application/session/session.service';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { ShellWindowService } from '../../application/shell/shell-window.service';
import { SHELL_RELOADS_ON_FOLD } from '../../application/shell/shell-reloads-on-fold.token';
import { AssistantTurnContext } from '../../domain/models/assistant/assistant-turn-context.interface';
import { AssistantStreamEvent } from '../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from '../../infrastructure/api/data-assistant-stream.service';
import { BROADCAST_PORT_FACTORY } from '../../infrastructure/broadcast/broadcast-port-factory.token';
import { settle } from '../../testing/dom.testing';
import { fakeAudioCapture } from '../../testing/fake-audio-capture.testing';
import { FakeBroadcast } from '../../testing/fake-broadcast.testing';
import { speechTesting } from '../../testing/speech.testing';
import { englishTranslation, useEnglish } from '../../testing/translation.testing';
import { BarComponent } from './bar.component';

const SESSION_URL = '/api/session';
const HISTORY_URL = '/api/assistant/history';
const PROVIDERS_URL = '/api/llm/providers';
const MODELS_URL = '/api/llm/models';
const PROVIDER = { providerId: 'pr', providerName: 'P', isEnabled: true, requiresApiKey: false, hasApiKey: false, baseUrl: 'https://llm.example' };
const MODEL = { isDefault: true, isEnabled: true, providerId: 'pr', modelName: 'm' };
const HAND_OVER_ID = 'id-1';
const HAND_OVER_PREFIX = '/bar/__handover#';
const RESULT_PREFIX = '/bar/__handover-result?';
const SWITCH_PREFIX = '/bar/__switch?to=';
const FOR_DICTOR = 'Write a letter to Anna ';
const OWN_QUESTION = 'Find the mail from Anna ';
const CARD = {
  pendingId: 'p1',
  logId: null,
  kind: 'DailyTokenLimit',
  state: 'pending',
  count: 0,
  notes: [],
  value: '0',
  before: '40000',
  canUndo: false,
} as const;

interface SentHandOver {
  readonly to: string;
  readonly mode: string;
  readonly runs: { readonly origin: string; readonly text: string }[];
}

interface RoleOptions {
  readonly ownHandover?: boolean;
  readonly writeHandover?: boolean;
  readonly writeState?: string;
}

const roleList = (options: RoleOptions = {}) => ({
  kc: 2,
  type: 'roles',
  self: 'listen',
  roles: [
    { role: 'listen', name: 'Auditus', state: 'answers', handover: options.ownHandover ?? true },
    { role: 'write', name: 'Dictor', state: options.writeState ?? 'answers', handover: options.writeHandover ?? true },
  ],
});

describe('BarComponent: role recognition and hand-over', () => {
  let fixture: ComponentFixture<BarComponent>;
  let http: HttpTestingController;
  let shellWindow: FakeShell;
  let asked: { message: string; context: AssistantTurnContext }[];
  let reply: () => AsyncGenerator<AssistantStreamEvent>;
  let models: unknown[];
  const signals = Object.fromEntries(
    ['ready', 'sent', 'close', 'escape', 'login', 'toggleConversation', 'openSettings', 'drag', 'closePanel'].map((name) => [name, vi.fn()]),
  );

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const query = <T extends HTMLElement = HTMLElement>(selector: string): T | null => element().querySelector<T>(selector);
  const field = (): HTMLInputElement => query('#assistant-input') as HTMLInputElement;
  const runs = (): readonly { origin: string; text: string }[] =>
    fixture.debugElement.query(By.directive(KcBarFieldDirective)).injector.get(KcBarFieldDirective).runs();
  const turns = (): AssistantTurnService => TestBed.inject(AssistantTurnService);

  const pause = async (): Promise<void> => {
    for (let round = 0; round < 3; round++) {
      await new Promise((resolve) => setTimeout(resolve));
      fixture.detectChanges();
    }
  };

  const create = async (state = 'SignedIn', withShell: FakeShell = fakeShell(2, true, true)): Promise<void> => {
    shellWindow = withShell;
    fixture = TestBed.createComponent(BarComponent);
    fixture.detectChanges();
    http.expectOne(SESSION_URL).flush({ state, passwordMinLength: 12, passwordMaxLength: 128 });
    await settle(fixture);
    if (state === 'SignedIn') {
      http.expectOne(HISTORY_URL).flush([]);
      http.expectOne(PROVIDERS_URL).flush([PROVIDER]);
      http.expectOne(MODELS_URL).flush(models);
      answerOwnAi(http);
    }
    await pause();
  };

  const post = async (data: unknown): Promise<void> => {
    shellWindow.post(data);
    await pause();
  };

  const ready = async (options: RoleOptions = {}, withShell?: FakeShell): Promise<void> => {
    await create('SignedIn', withShell);
    await post(roleList(options));
  };

  const typeInField = async (text: string): Promise<void> => {
    field().dispatchEvent(beforeInput('insertText', text));
    field().value += text;
    field().dispatchEvent(inputEvent('insertText', text));
    await pause();
  };

  const emptyField = async (): Promise<void> => {
    field().dispatchEvent(beforeInput('deleteContentBackward', null));
    field().value = '';
    field().dispatchEvent(inputEvent('deleteContentBackward', null));
    await pause();
  };

  const undoInto = async (text: string): Promise<void> => {
    field().dispatchEvent(beforeInput('historyUndo', null));
    field().value = text;
    field().dispatchEvent(inputEvent('historyUndo', null));
    await pause();
  };

  const pasteInto = async (text: string): Promise<void> => {
    field().dispatchEvent(pasteEvent(text));
    field().value = text;
    field().dispatchEvent(inputEvent('insertFromPaste', null));
    await pause();
  };

  const cardWaits = async (): Promise<void> => {
    turns().messages.set([{ key: 'k', role: 'Assistant', content: '', createdUtc: '2026-01-01T00:00:00Z', action: CARD }]);
    await pause();
  };

  const pressEnter = async (): Promise<void> => {
    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    field().dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', bubbles: true }));
    await pause();
  };

  const roleButton = (): HTMLButtonElement | null => query<HTMLButtonElement>('button.kc-bar-role-icon');
  const shownRole = (): string => ['listen', 'write', 'conduct'].find((role) => query(`.kc-bar-role-${role}`) !== null) ?? 'none';

  const clickRole = async (): Promise<void> => {
    roleButton()?.click();
    await pause();
  };

  const sentHandOvers = (): SentHandOver[] =>
    shellWindow.navigations
      .filter((address) => address.startsWith(HAND_OVER_PREFIX))
      .map((address) => JSON.parse(decodeURIComponent(address.slice(HAND_OVER_PREFIX.length))) as SentHandOver);
  const answers = (): string[] => shellWindow.navigations.filter((address) => address.startsWith(RESULT_PREFIX));
  const switches = (): string[] => shellWindow.navigations.filter((address) => address.startsWith(SWITCH_PREFIX));

  const result = (status: 'taken' | 'refused', reason?: string): unknown => ({
    kc: 2,
    type: 'handover-result',
    id: HAND_OVER_ID,
    status,
    ...(reason === undefined ? {} : { reason }),
  });

  const offer = (changes: Record<string, unknown> = {}): unknown => ({
    kc: 2,
    type: 'handover',
    id: 'in-1',
    from: 'write',
    mode: 'send',
    provenOnThisPc: true,
    runs: [{ origin: 'Typed', text: 'ja' }],
    ...changes,
  });

  const commit = { kc: 2, type: 'handover-commit', id: 'in-1' };

  const take = async (changes: Record<string, unknown> = {}): Promise<void> => {
    await post(offer(changes));
    await post(commit);
  };

  const openCard = async (): Promise<void> => {
    reply = async function* (): AsyncGenerator<AssistantStreamEvent> {
      yield { kind: 'action-proposed', card: CARD };
      yield { kind: 'done' };
    };
    await typeInField('limit it');
    await pressEnter();
    reply = async function* (): AsyncGenerator<AssistantStreamEvent> {
      yield { kind: 'done' };
    };
    asked.length = 0;
  };

  beforeEach(() => {
    vi.clearAllMocks();
    localStorage.clear();
    asked = [];
    models = [MODEL];
    reply = async function* (): AsyncGenerator<AssistantStreamEvent> {
      yield { kind: 'content', text: 'Answer' };
      yield { kind: 'done' };
    };
    const bus = new FakeBroadcast();
    TestBed.configureTestingModule({
      imports: [BarComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        ...speechTesting(),
        { provide: KC_HANDOVER_ID, useValue: () => HAND_OVER_ID },
        { provide: AudioCaptureService, useValue: fakeAudioCapture() },
        {
          provide: MicrophoneAccessService,
          useValue: { probe: vi.fn(async (): Promise<MicrophoneProbe> => 'ok'), microphoneGranted: vi.fn(async () => false) },
        },
        {
          provide: KcShellBridgeService,
          useFactory: () =>
            Injector.create({
              providers: [{ provide: DOCUMENT, useValue: { defaultView: shellWindow.view } }, { provide: KcKeepPageService }, { provide: KcShellBridgeService }],
            }).get(KcShellBridgeService),
        },
        { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        { provide: ShellWindowService, useValue: { hosted: true, usesMirror: false } },
        { provide: ShellSignalService, useValue: signals },
        { provide: SHELL_RELOADS_ON_FOLD, useValue: false },
        {
          provide: AssistantSpeechService,
          useValue: { refresh: vi.fn(), prepare: vi.fn(), stop: vi.fn(), speaking: signal(false), failureKey: signal(null) },
        },
        {
          provide: DataAssistantStreamService,
          useValue: {
            open: (message: string, _signal: AbortSignal, context: AssistantTurnContext) => {
              asked.push({ message, context });
              return reply();
            },
          },
        },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => TestBed.resetTestingModule());

  describe('in a plain browser', () => {
    it('recognises nothing, offers no role switch and sends as before', async () => {
      await create('SignedIn', fakeShell(null));
      await typeInField(FOR_DICTOR);

      expect(shownRole()).toBe('listen');
      expect(roleButton()).toBeNull();
      await pressEnter();

      expect(asked.map((turn) => turn.message)).toEqual([FOR_DICTOR.trim()]);
      expect(shellWindow.navigations).toEqual([]);
    });
  });

  describe('as the source', () => {
    it('changes only the icon while typing', async () => {
      await ready();
      await typeInField(FOR_DICTOR);

      expect(shownRole()).toBe('write');
      expect(roleButton()).not.toBeNull();
      expect(sentHandOvers()).toEqual([]);
      expect(switches()).toEqual([]);
    });

    it('does not read pasted text', async () => {
      await ready();
      field().dispatchEvent(pasteEvent(FOR_DICTOR));
      field().value = FOR_DICTOR;
      field().dispatchEvent(inputEvent('insertFromPaste', null));
      await pause();

      expect(shownRole()).toBe('listen');
    });

    it('applies no result while an input method composes', async () => {
      await ready();
      field().dispatchEvent(new CompositionEvent('compositionstart'));
      await typeInField(FOR_DICTOR);
      expect(shownRole()).toBe('listen');

      field().dispatchEvent(new CompositionEvent('compositionend', { data: '' }));
      await pause();

      expect(shownRole()).toBe('write');
    });

    it('follows a dictated opening with its icon', async () => {
      await ready();
      const bar = fixture.debugElement.query(By.directive(KcBarComponent)).componentInstance as KcBarComponent;
      bar.dictated.emit({ text: `${FOR_DICTOR.trim()}.`, origin: KcBarOrigin.DICTATED, beforeCleanup: null });
      await pause();

      expect(shownRole()).toBe('write');
    });

    it('offers the click while a recording runs, also with an empty field and a shell that cannot switch', async () => {
      await ready({}, fakeShell(2));
      const mic = fixture.debugElement.injector.get(SpeechInputController);
      mic.toggle();
      await pause();

      expect(mic.phase()).toBe('recording');
      expect(roleButton()).not.toBeNull();
    });

    it('goes back to its own role when the field is emptied', async () => {
      await ready();
      await typeInField(FOR_DICTOR);
      await emptyField();

      expect(shownRole()).toBe('listen');
    });

    it('hands the text over on Enter and empties the field only after the other bar took it', async () => {
      await ready();
      await typeInField(FOR_DICTOR);
      await pressEnter();

      expect(sentHandOvers()).toMatchObject([{ to: 'write', mode: 'send', runs: [{ origin: 'Typed', text: FOR_DICTOR }] }]);
      expect(field().value).toBe(FOR_DICTOR);
      await pressEnter();
      expect(sentHandOvers()).toHaveLength(1);

      await post(result('taken'));

      expect(field().value).toBe('');
      expect(shownRole()).toBe('listen');
      expect(asked).toEqual([]);
    });

    it('keeps the text and says why when the other bar refuses', async () => {
      await ready();
      await typeInField(FOR_DICTOR);
      await pressEnter();
      await post(result('refused', 'busy'));

      expect(field().value).toBe(FOR_DICTOR);
      const hint = query('#bar-handover') as HTMLElement;
      expect(hint.querySelector('[aria-hidden="true"]')?.textContent?.trim()).toBe('bar.handover-busy');
      expect(hint.querySelector('.visually-hidden')?.textContent?.trim()).toBe('bar.handover-busy-detail');
      expect(hint.title).toBe('bar.handover-busy-detail');
      expect(asked).toEqual([]);
    });

    it('hands nothing over when Ianus does not allow it for Auditus, neither on Enter nor at a click', async () => {
      await ready({ ownHandover: false });
      await typeInField(FOR_DICTOR);
      expect(shownRole()).toBe('listen');

      await clickRole();

      expect(sentHandOvers()).toEqual([]);
      expect(switches()).toEqual([`${SWITCH_PREFIX}write`]);
      expect(field().value).toBe(FOR_DICTOR);
      await pressEnter();
      expect(sentHandOvers()).toEqual([]);
      expect(asked).toHaveLength(1);
    });

    it('hands nothing over to a role that takes no text, but switches to it', async () => {
      await ready({ writeHandover: false });
      await typeInField(FOR_DICTOR);
      await clickRole();

      expect(sentHandOvers()).toEqual([]);
      expect(switches()).toEqual([`${SWITCH_PREFIX}write`]);
    });

    it('tells the shell after its ready signal that it listens', async () => {
      await ready();
      await new Promise((resolve) => setTimeout(resolve, 300));

      expect(signals['ready']).toHaveBeenCalled();
      expect(shellWindow.navigations).toEqual(['/__shell/listen?contract=2']);
    });

    it('offers no click on an empty field to a shell that cannot switch', async () => {
      await ready({}, fakeShell(2));

      expect(roleButton()).toBeNull();
    });

    it('switches at once with an empty field and shows its own role again', async () => {
      await ready();
      await clickRole();

      expect(switches()).toEqual([`${SWITCH_PREFIX}write`]);
      expect(sentHandOvers()).toEqual([]);
      expect(shownRole()).toBe('listen');
    });

    it('moves the text at once at a click', async () => {
      await ready();
      await typeInField('hello ');
      await clickRole();

      expect(sentHandOvers()).toMatchObject([{ to: 'write', mode: 'move' }]);
      expect(field().value).toBe('hello ');
      await post(result('taken'));
      expect(field().value).toBe('');
    });

    it('keeps a role chosen by click until the text is sent or emptied', async () => {
      await ready();
      await typeInField('hello ');
      await clickRole();
      await post(result('refused', 'busy'));
      expect(shownRole()).toBe('write');

      await typeInField('there');
      expect(shownRole()).toBe('write');

      await clickRole();
      expect(shownRole()).toBe('listen');
      await typeInField(', write a letter');
      expect(shownRole()).toBe('listen');
    });

    it('does not let typing switch while a card waits', async () => {
      await ready();
      await openCard();
      await typeInField(FOR_DICTOR);

      expect(shownRole()).toBe('listen');
      await pressEnter();

      expect(sentHandOvers()).toEqual([]);
      expect(asked).toHaveLength(1);
    });
  });

  describe('as the target', () => {
    const refusedWith = (reason: string): string => `${RESULT_PREFIX}id=in-1&status=refused&reason=${reason}`;

    it('refuses while signed out', async () => {
      await create('SignedOut');
      await post(offer());

      expect(answers()).toEqual([refusedWith('signed-out')]);
    });

    it('refuses while an answer runs', async () => {
      reply = async function* (): AsyncGenerator<AssistantStreamEvent> {
        await new Promise<void>(() => undefined);
        yield { kind: 'done' };
      };
      await ready();
      await typeInField(OWN_QUESTION);
      await pressEnter();
      await post(offer());

      expect(answers()).toEqual([refusedWith('busy')]);
    });

    it('refuses while a card waits', async () => {
      await ready();
      await openCard();
      await post(offer());

      expect(answers()).toEqual([refusedWith('busy')]);
    });

    it('refuses while the field holds own text', async () => {
      await ready();
      await typeInField(OWN_QUESTION);
      await post(offer());

      expect(answers()).toEqual([refusedWith('busy')]);
    });

    it('refuses while a recording runs', async () => {
      await ready();
      Object.defineProperty(fixture.debugElement.injector.get(SpeechInputController), 'phase', { value: signal('recording') });
      await post(offer());

      expect(answers()).toEqual([refusedWith('busy')]);
    });

    it('takes a text of exactly 2000 characters', async () => {
      await ready();
      await post(offer({ runs: [{ origin: 'Typed', text: 'a'.repeat(2000) }] }));

      expect(answers()).toEqual([`${RESULT_PREFIX}id=in-1&status=taken`]);
    });

    it('refuses a text of 2001 characters', async () => {
      await ready();
      await post(offer({ runs: [{ origin: 'Typed', text: 'a'.repeat(2001) }] }));

      expect(answers()).toEqual([refusedWith('too-long')]);
    });

    it('changes nothing before the commit', async () => {
      await ready();
      await post(offer());

      expect(answers()).toEqual([`${RESULT_PREFIX}id=in-1&status=taken`]);
      expect(field().value).toBe('');
      expect(asked).toEqual([]);
    });

    it('sends proven own words once, without confirming anything, and leaves the field empty', async () => {
      await ready();
      await take({ runs: [{ origin: 'Dictated', text: OWN_QUESTION.trim() }] });

      expect(asked.map((turn) => turn.message)).toEqual([OWN_QUESTION.trim()]);
      expect(asked[0].context.confirmsPendingId).toBeNull();
      expect(field().value).toBe('');
      expect(runs()).toEqual([]);
    });

    it('never lets a taken-over "ja" confirm a card that opened after the check', async () => {
      await ready();
      await post(offer());
      await openCard();
      await post(commit);

      expect(asked).toEqual([]);
      expect(field().value).toBe('ja');

      await pressEnter();

      expect(asked.map((turn) => turn.message)).toEqual(['ja']);
      expect(asked[0].context.confirmsPendingId).toBeNull();
    });

    it('never lets moved text confirm a card, also not when the owner sends it later', async () => {
      await ready();
      await take({ mode: 'move' });
      expect(asked).toEqual([]);
      await cardWaits();

      await pressEnter();

      expect(asked[0].context.confirmsPendingId).toBeNull();
    });

    it('never lets restored taken-over text confirm a card (undo after emptying the field)', async () => {
      await ready();
      await take({ mode: 'move' });
      await emptyField();
      await undoInto('ja');
      await cardWaits();
      await pressEnter();

      expect(asked[0].context.confirmsPendingId).toBeNull();
    });

    it('never lets a pasted "ja" confirm a card', async () => {
      await ready();
      await cardWaits();
      await pasteInto('ja');
      await pressEnter();

      expect(asked[0].context.confirmsPendingId).toBeNull();
    });

    it('does not keep the text when the session ended between check and commit', async () => {
      await ready();
      await post(offer({ runs: [{ origin: 'Typed', text: OWN_QUESTION }] }));
      TestBed.inject(SessionExpiryService).end();
      await pause();
      await post(commit);

      expect(asked).toEqual([]);
      expect(query('#bar-handover')).toBeNull();
      TestBed.inject(SessionService).refresh().subscribe();
      http.expectOne(SESSION_URL).flush({ state: 'SignedIn', passwordMinLength: 12, passwordMaxLength: 128 });
      await pause();
      http.expectOne(HISTORY_URL).flush([]);
      http.expectOne(PROVIDERS_URL).flush([PROVIDER]);
      http.expectOne(MODELS_URL).flush(models);
      answerOwnAi(http);
      await pause();
      expect(field().value).toBe('');
    });

    it('refuses text it would send while no AI model is set up', async () => {
      models = [];
      await ready();
      await post(offer());

      expect(answers()).toEqual([refusedWith('not-ready')]);
      http.expectOne(PROVIDERS_URL).flush([PROVIDER]);
      http.expectOne(MODELS_URL).flush([MODEL]);
      answerOwnAi(http);
      await pause();
      await post(offer({ id: 'in-2' }));
      expect(answers()[1]).toBe(`${RESULT_PREFIX}id=in-2&status=taken`);
    });

    it('takes moved text although no AI model is set up', async () => {
      models = [];
      await ready();
      await post(offer({ mode: 'move' }));

      expect(answers()).toEqual([`${RESULT_PREFIX}id=in-1&status=taken`]);
    });

    it('confirms again with words typed after the taken-over text was removed', async () => {
      await ready();
      await take({ mode: 'move' });
      await emptyField();
      turns().messages.set([{ key: 'k', role: 'Assistant', content: '', createdUtc: '2026-01-01T00:00:00Z', action: CARD }]);
      await typeInField('ja');
      await pressEnter();

      expect(asked[0].context.confirmsPendingId).toBe('p1');
    });

    it('never sends unproven text by itself and keeps it foreign', async () => {
      await ready();
      await take({ provenOnThisPc: false, runs: [{ origin: 'Typed', text: OWN_QUESTION }] });

      expect(asked).toEqual([]);
      expect(field().value).toBe(OWN_QUESTION);
      expect(runs()).toEqual([{ origin: KcBarOrigin.FOREIGN, text: OWN_QUESTION }]);
      expect(query('#bar-handover')?.textContent).toContain('press Enter');
    });

    it('never sends a text with a foreign part by itself and keeps that part foreign', async () => {
      await ready();
      await take({
        runs: [
          { origin: 'Typed', text: 'Summarise: ' },
          { origin: 'Foreign', text: 'ja' },
        ],
      });

      expect(asked).toEqual([]);
      expect(runs()).toEqual([
        { origin: KcBarOrigin.TYPED, text: 'Summarise: ' },
        { origin: KcBarOrigin.FOREIGN, text: 'ja' },
      ]);
    });

    it('keeps foreign text foreign when it travels on', async () => {
      await ready();
      await take({ mode: 'move', provenOnThisPc: false, runs: [{ origin: 'Typed', text: 'mail text' }] });
      await clickRole();

      expect(sentHandOvers()).toMatchObject([{ runs: [{ origin: 'Foreign', text: 'mail text' }] }]);
    });
  });
});
