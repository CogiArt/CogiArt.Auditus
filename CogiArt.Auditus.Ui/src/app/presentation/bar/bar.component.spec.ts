// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { KC_SPEECH_SETTINGS_OPENER } from '@cogiart/common/core';
import { SpeechSettingsRevisionService } from '@cogiart/common/speech/settings/speech-settings-revision.service';
import { SpeechInputController } from '@cogiart/common/speech/input/speech-input.controller';
import { AssistantSpeechService } from '../../application/assistant/assistant-speech.service';
import { NoteWritingReadinessService } from '../../application/ai-settings/note-writing-readiness.service';
import { AssistantTurnService } from '../../application/assistant/assistant-turn.service';
import { SessionExpiryService } from '../../application/session/session-expiry.service';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { ShellWindowService } from '../../application/shell/shell-window.service';
import { SHELL_RELOADS_ON_FOLD } from '../../application/shell/shell-reloads-on-fold.token';
import { AssistantStreamEvent } from '../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from '../../infrastructure/api/data-assistant-stream.service';
import { BROADCAST_PORT_FACTORY } from '../../infrastructure/broadcast/broadcast-port-factory.token';
import { settle, typeInto } from '../../testing/dom.testing';
import { FakeBroadcast } from '../../testing/fake-broadcast.testing';
import { speechTesting } from '../../testing/speech.testing';
import { englishTranslation, useEnglish } from '../../testing/translation.testing';
import { BarComponent } from './bar.component';

const SESSION_URL = '/api/session';
const HISTORY_URL = '/api/assistant/history';
const PREFERENCES_URL = '/api/preferences';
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
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

describe('BarComponent', () => {
  let fixture: ComponentFixture<BarComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let bus: FakeBroadcast;
  let signals: Record<string, ReturnType<typeof vi.fn>>;
  let speech: Record<string, unknown>;

  const session = (state: string) => ({ state, passwordMinLength: 12, passwordMaxLength: 128 });

  let reply: () => AsyncGenerator<AssistantStreamEvent>;

  const answer = async function* (): AsyncGenerator<AssistantStreamEvent> {
    yield { kind: 'content', text: 'Answer' };
    yield { kind: 'done' };
  };

  const create = async (state = 'SignedIn', reloadsOnFold = true): Promise<void> => {
    bus = new FakeBroadcast();
    signals = Object.fromEntries(
      ['ready', 'sent', 'close', 'escape', 'login', 'toggleConversation', 'openSettings', 'drag', 'closePanel'].map((name) => [name, vi.fn()]),
    );
    speech = { refresh: vi.fn(), prepare: vi.fn(), stop: vi.fn(), speaking: signal(false), failureKey: signal(null) };
    TestBed.configureTestingModule({
      imports: [BarComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        ...speechTesting(),
        { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        { provide: ShellWindowService, useValue: { hosted: true, usesMirror: false } },
        { provide: ShellSignalService, useValue: signals },
        { provide: SHELL_RELOADS_ON_FOLD, useValue: reloadsOnFold },
        { provide: AssistantSpeechService, useValue: speech },
        {
          provide: DataAssistantStreamService,
          useValue: { open: () => reply() },
        },
      ],
    });
    TestBed.overrideProvider(NoteWritingReadinessService, { useValue: { problem: signal(null), refresh: vi.fn() } });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(BarComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne(SESSION_URL).flush(session(state));
    await settle(fixture);
    if (state === 'SignedIn') {
      http.expectOne(HISTORY_URL).flush([]);
      http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'klacks', language: 'en' });
    }
    await settle(fixture);
  };

  const field = (): HTMLInputElement => host.querySelector<HTMLInputElement>('#assistant-input')!;

  const ask = async (text: string): Promise<void> => {
    typeInto(field(), text);
    await settle(fixture);
    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    await new Promise((resolve) => setTimeout(resolve));
    await settle(fixture);
  };

  beforeEach(() => (reply = answer));

  const press = (key: string): void => {
    field().dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
  };

  const escape = async (): Promise<void> => {
    press('Escape');
    await settle(fixture);
  };

  const foldButton = (): HTMLButtonElement => host.querySelector<HTMLButtonElement>('.kc-bar-fold')!;
  const reason = (): string => host.querySelector('#bar-fold-refused')?.textContent?.trim() ?? '';

  const type = async (text: string): Promise<void> => {
    typeInto(field(), text);
    await settle(fixture);
  };

  const expectNoFold = (): void => {
    expect(signals['escape']).not.toHaveBeenCalled();
    expect(signals['close']).not.toHaveBeenCalled();
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  it('shows the theme the server keeps, although the text window was never open here', async () => {
    localStorage.clear();
    await create();

    expect(document.documentElement.getAttribute('data-theme')).toBe('klacks');
  });

  it('reports ready once and asks for no start greeting and no setup guide', async () => {
    await create();

    expect(signals['ready']).toHaveBeenCalledOnce();
    expect(document.documentElement.classList).toContain('auditus-bar-page');
  });

  it('sends the shell a fresh random id for every question', async () => {
    await create();

    await ask('one');
    await ask('two');

    const ids = signals['sent'].mock.calls.map(([id]) => id as string);
    expect(ids).toHaveLength(2);
    expect(ids[0]).toMatch(UUID);
    expect(ids[1]).toMatch(UUID);
    expect(ids[0]).not.toBe(ids[1]);
    expect(TestBed.inject(AssistantTurnService).messages().map((line) => line.content)).toEqual(['one', 'Answer', 'two', 'Answer']);
  });

  it('shows the sign-in row without a session and asks the shell for the sign-in page', async () => {
    await create('SignedOut');

    expect(field()).toBeNull();
    host.querySelector<HTMLButtonElement>('#bar-sign-in')!.click();

    expect(signals['login']).toHaveBeenCalledOnce();
  });

  it('opens the sign-in page itself in an ordinary browser, where no shell would do it', async () => {
    await create('SignedOut');
    (TestBed.inject(ShellWindowService) as { hosted: boolean }).hosted = false;
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    host.querySelector<HTMLButtonElement>('#bar-sign-in')!.click();

    expect(navigate).toHaveBeenCalledWith('/login');
    expect(signals['login']).not.toHaveBeenCalled();
  });

  it('empties itself when the session ends and never changes the route', async () => {
    await create();
    await ask('one');
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate');
    vi.spyOn(router, 'url', 'get').mockReturnValue('/bar');

    TestBed.inject(SessionExpiryService).end();
    await settle(fixture);

    expect(navigate).not.toHaveBeenCalled();
    expect(host.querySelector('#bar-sign-in')).not.toBeNull();
    expect(TestBed.inject(AssistantTurnService).messages()).toEqual([]);
  });

  it('passes Escape to the shell, which hides the panel first', async () => {
    await create();

    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));

    expect(signals['escape']).toHaveBeenCalledOnce();
    expect(signals['close']).not.toHaveBeenCalled();
  });

  it('stops a spoken answer that keeps the microphone listening once the window is hidden', async () => {
    await create();
    const mic = fixture.debugElement.injector.get(SpeechInputController);
    const listening = signal(true);
    Object.defineProperty(mic, 'listening', { value: listening });

    expect(speech['stop']).not.toHaveBeenCalled();
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
    document.dispatchEvent(new Event('visibilitychange'));
    await settle(fixture);

    expect(speech['stop']).toHaveBeenCalled();
  });

  it('opens the settings in the text window from the speech hint', async () => {
    await create();

    fixture.debugElement.injector.get(KC_SPEECH_SETTINGS_OPENER)();

    expect(signals['openSettings']).toHaveBeenCalledOnce();
  });

  describe('while the shell loads the pages again on fold', () => {
    it('neither folds on Escape nor on the fold button while text is in the field, and says why', async () => {
      await create();
      await type('not sent yet');
      expect(reason()).toBe('');

      await escape();
      expectNoFold();
      expect(reason()).toBe('Stays open: text is not sent yet.');

      foldButton().click();
      await settle(fixture);
      expectNoFold();
      expect(field().value).toBe('not sent yet');

      await type('');
      expect(reason()).toBe('');
      foldButton().click();
      expect(signals['close']).toHaveBeenCalledOnce();
    });

    it('does not fold on an Escape pressed right after Enter, while the answer runs', async () => {
      reply = async function* (): AsyncGenerator<AssistantStreamEvent> {
        await new Promise<void>(() => undefined);
        yield { kind: 'done' };
      };
      await create();
      await type('question');

      press('Enter');
      press('Escape');
      await settle(fixture);

      expectNoFold();
      expect(signals['toggleConversation']).toHaveBeenCalledOnce();

      await escape();
      foldButton().click();
      await settle(fixture);
      expectNoFold();
      expect(signals['toggleConversation']).toHaveBeenCalledOnce();
      expect(reason()).toBe('Stays open: the answer is still running.');
    });

    it('hides the panel but does not fold while a card waits', async () => {
      reply = async function* (): AsyncGenerator<AssistantStreamEvent> {
        yield { kind: 'action-proposed', card: CARD };
        yield { kind: 'done' };
      };
      await create();
      await ask('question');

      await escape();
      expectNoFold();
      expect(signals['toggleConversation']).toHaveBeenCalledOnce();

      await escape();
      foldButton().click();
      await settle(fixture);
      expectNoFold();
      expect(reason()).toBe('Stays open: a card waits for your answer.');
    });

    it('does not fold while dictated text is still being recognised', async () => {
      await create();
      const mic = fixture.debugElement.injector.get(SpeechInputController);
      Object.defineProperty(mic, 'phase', { value: signal('transcribing') });
      await type(' ');

      await escape();

      expectNoFold();
    });
  });

  describe('once the shell only hides on fold', () => {
    it('passes Escape on and folds although text is in the field', async () => {
      await create('SignedIn', false);
      await type('not sent yet');

      await escape();
      foldButton().click();

      expect(signals['escape']).toHaveBeenCalledOnce();
      expect(signals['close']).toHaveBeenCalledOnce();
      expect(reason()).toBe('');
    });
  });

  it('reads the voice state again when it gets the focus', async () => {
    await create();
    const refresh = speech['refresh'] as ReturnType<typeof vi.fn>;
    refresh.mockClear();

    window.dispatchEvent(new Event('focus'));
    await settle(fixture);

    expect(refresh).toHaveBeenCalledOnce();
  });

  it('reads voice and microphone state again when the speech settings were changed', async () => {
    await create();
    const refresh = speech['refresh'] as ReturnType<typeof vi.fn>;
    refresh.mockClear();

    TestBed.inject(SpeechSettingsRevisionService).changed();
    await settle(fixture);

    expect(refresh).toHaveBeenCalledOnce();
  });

  it('stops all speech whenever the window is hidden', async () => {
    await create();
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');

    document.dispatchEvent(new Event('visibilitychange'));
    await settle(fixture);

    expect(speech['stop']).toHaveBeenCalled();
  });

  it('closes an open panel when the session ends', async () => {
    await create();
    await ask('one');

    TestBed.inject(SessionExpiryService).end();
    await settle(fixture);

    expect(bus.posted).toContainEqual({ type: 'close-panel' });
  });
});
