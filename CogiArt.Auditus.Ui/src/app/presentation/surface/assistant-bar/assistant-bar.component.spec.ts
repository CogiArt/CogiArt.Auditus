// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { beforeInput, inputEvent, pasteEvent } from '@cogiart/common/bar/testing/input-events.testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { NgZone, signal } from '@angular/core';
import { NavigationError, Router } from '@angular/router';
import { TranslateLoader, TranslateService } from '@ngx-translate/core';
import { Subject } from 'rxjs';
import { ComponentFixture, TestBed, TestComponentRenderer } from '@angular/core/testing';
import { KC_BAR_GRIP_STEP, KcBarOrigin } from '@cogiart/common/bar';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { KC_SPEECH_SETTINGS_OPENER, kcTranslateLoader } from '@cogiart/common/core';
import { KC_PAGE_LOADER, kcReloadOnChunkError } from '@cogiart/common/reload';
import {
  SpeechInputController,
  SpeechPlaybackQueueService,
  SpeechReason,
  SpeechSettingsRevisionService,
  SpeechStorageKeys,
  TalkKey,
} from '@cogiart/common/speech';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { MicrophoneAccessService } from '@cogiart/common/speech/media/microphone-access.service';
import { AssistantBarCollapseService } from '../../../application/assistant/assistant-bar-collapse.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { WAIT } from '../../../application/polling/wait.token';
import { AUDITUS_STORAGE_PREFIX } from '../../../domain/constants/cogiart-common.constants';
import { StartGreetingAnswer } from '../../../domain/models/assistant/start-greeting-answer.interface';
import { AssistantHistoryItem } from '../../../domain/models/assistant/assistant-history-item.interface';
import { AssistantStreamEvent } from '../../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from '../../../infrastructure/api/data-assistant-stream.service';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { fakeAudioCapture, FakeAudioCapture } from '../../../testing/fake-audio-capture.testing';
import { FakeSpeechApi, READY_SPEECH } from '../../../testing/fake-speech-api.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { speechTesting } from '../../../testing/speech.testing';
import { BROADCAST_PORT_FACTORY } from '../../../infrastructure/broadcast/broadcast-port-factory.token';
import { FakeBroadcast } from '../../../testing/fake-broadcast.testing';
import { BAR_FRAME } from '../../../testing/bar-frame.testing';
import { startGreetingOf } from '../../../testing/start-greeting.testing';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantBarComponent } from './assistant-bar.component';
import { AssistantBarInput } from './assistant-bar-input.service';

const HISTORY_URL = '/api/assistant/history';
const WELCOME_URL = '/api/assistant/welcome';
const GUIDE_AT_START_URL = '/api/channel-setup/auto-open?atStart=true';
const PHONE_USER_AGENT = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1';
const GRIP_LABEL = 'Move the bar';
const GRIP_HINT = 'Drag to move the bar. Arrow keys move it, Home resets its position';
const DOUBLE_CLICK_GUARD_MS = 500;
const COLLAPSE_LABEL = 'Fold the bar away';
const EXPAND_LABEL = 'Expand the input';
const OFFSET_KEY = 'auditus.assistant-bar-offset';
const COLLAPSED_KEY = 'auditus.assistant-bar-collapsed';
const VIEWPORT = { width: 1000, height: 800 };
const RAIL_WIDTH = 100;
const HEADER_HEIGHT = 65;
const FOOTER_HEIGHT = 24;
const DEFAULT_ROW = { left: 100, top: 700, right: 900, bottom: 760 };
const DEFAULT_BUBBLE = { left: 846, top: 708, right: 890, bottom: 752 };
const TALK_MODE_ON = 'on';
const NOT_CONFIGURED_SPEECH = { engine: 'LocalStt', ready: false, reason: SpeechReason.NOT_CONFIGURED, chosenModel: 'NotNeeded' } as const;
const TRANSLATION = /translate\((-?\d+)px, (-?\d+)px\)/;

describe('AssistantBarComponent', () => {
  let fixture: ComponentFixture<AssistantBarComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let turns: AssistantTurnService;
  let release: () => void;
  let welcomeBody: unknown;
  let open: ReturnType<typeof vi.fn>;
  let mic: SpeechInputController;
  let api: FakeSpeechApi;
  let capture: FakeAudioCapture;
  let access: { probe: ReturnType<typeof vi.fn>; microphoneGranted: ReturnType<typeof vi.fn> };
  let playback: SpeechPlaybackQueueService;
  let opened: number;
  let speech: {
    refresh: ReturnType<typeof vi.fn>;
    prepare: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    speaking: ReturnType<typeof signal<boolean>>;
    failureKey: ReturnType<typeof signal<string | null>>;
    enabled: ReturnType<typeof signal<boolean>>;
    greetingSpoken: ReturnType<typeof signal<boolean>>;
    speakGreeting: ReturnType<typeof vi.fn>;
  };

  const create = async (history: AssistantHistoryItem[] = [], welcome: StartGreetingAnswer | null = null, asksWelcome = true): Promise<void> => {
    const gate = new Promise<void>((resolve) => (release = resolve));
    open = vi.fn(async function* (): AsyncGenerator<AssistantStreamEvent> {
      yield { kind: 'start' };
      yield { kind: 'content', text: 'Answer' };
      await gate;
      yield { kind: 'done' };
    });
    speech = {
      refresh: vi.fn(),
      prepare: vi.fn(),
      stop: vi.fn(),
      speaking: signal(false),
      failureKey: signal<string | null>(null),
      enabled: signal(false),
      greetingSpoken: signal(false),
      speakGreeting: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [AssistantBarComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new BundledTranslateLoader()) },
        { provide: DataAssistantStreamService, useValue: { open } },
        { provide: AssistantSpeechService, useValue: speech },
        ...speechTesting(api),
        { provide: AudioCaptureService, useValue: capture },
        { provide: MicrophoneAccessService, useValue: access },
        { provide: KC_SPEECH_SETTINGS_OPENER, useValue: () => (opened += 1) },
        { provide: WAIT, useValue: new ManualWait().wait },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    turns = TestBed.inject(AssistantTurnService);
    TestBed.inject(Router).navigated = true;
    playback = TestBed.inject(SpeechPlaybackQueueService);
    fixture = TestBed.createComponent(AssistantBarComponent);
    mic = fixture.debugElement.injector.get(SpeechInputController);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: HISTORY_URL }).flush(history);
    // A page of several apps may not write the offer; it sends nothing for it.
    if (TestBed.inject(KC_FRAME_OUTSIDE, null, { optional: true }) === null) {
      http.expectOne({ method: 'POST', url: GUIDE_AT_START_URL }).flush({ claimed: false, overview: null });
    } else {
      http.expectNone({ method: 'POST', url: GUIDE_AT_START_URL });
    }
    if (asksWelcome) {
      const request = http.expectOne({ method: 'POST', url: WELCOME_URL });
      welcomeBody = request.request.body;
      if (welcome === null) request.flush(null, { status: 204, statusText: 'No Content' });
      else request.flush(welcome);
    }
    await settle(fixture);
    const translate = TestBed.inject(TranslateService);
    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(translate.instant('bar.send')).not.toBe('bar.send');
    });
  };
  const input = (): HTMLInputElement => host.querySelector('#assistant-input') as HTMLInputElement;
  const sendButton = (): HTMLButtonElement | null => host.querySelector(BAR_FRAME.send);
  const originalButton = (): HTMLButtonElement | null => host.querySelector('#assistant-insert-original');
  const stopButton = (): HTMLButtonElement | null => host.querySelector(BAR_FRAME.stop);
  const collapseButton = (): HTMLButtonElement => host.querySelector(BAR_FRAME.fold) as HTMLButtonElement;
  const roundButton = (): HTMLButtonElement | null => host.querySelector('#assistant-bar-expand');
  const toggle = (): HTMLButtonElement => host.querySelector(BAR_FRAME.conversation) as HTMLButtonElement;
  const press = async (key: string, target: Element = input(), init: KeyboardEventInit = {}): Promise<void> => {
    target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init }));
    await settle(fixture);
  };

  const flush = async (): Promise<void> => {
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();
  };
  const recognitionReady = async (): Promise<void> => {
    api.statusValue = READY_SPEECH;
    mic.refresh();
    await flush();
  };

  beforeEach(() => {
    globalThis.localStorage.clear();
    opened = 0;
    capture = fakeAudioCapture();
    access = { probe: vi.fn(async () => 'ok'), microphoneGranted: vi.fn(async () => true) };
    api = new FakeSpeechApi();
    api.statusValue = NOT_CONFIGURED_SPEECH;
  });

  afterEach(() => {
    release?.();
    http.verify();
    globalThis.localStorage.clear();
  });

  describe('a page part that cannot be loaded', () => {
    const ORIGIN = 'https://app.example.com';
    const assign = vi.fn();
    const missingPart = (): void =>
      TestBed.runInInjectionContext(() =>
        kcReloadOnChunkError({ error: new TypeError('Failed to fetch dynamically imported module'), url: '/notes', id: 1 } as NavigationError),
      );
    const notice = (): Element | null => document.body.querySelector('kc-reload-notice');

    beforeEach(() => {
      assign.mockReset();
      globalThis.sessionStorage.clear();
      TestBed.configureTestingModule({
        providers: [
          {
            provide: KC_PAGE_LOADER,
            useValue: { origin: ORIGIN, baseUri: `${ORIGIN}/`, assign, reachable: async () => true },
          },
        ],
      });
    });

    afterEach(() => {
      notice()?.remove();
      globalThis.sessionStorage.clear();
    });

    it('shows the notice instead of reloading while the line holds unsent text', async () => {
      await create();
      typeInto(input(), 'Not sent yet');
      await settle(fixture);

      missingPart();
      await flush();

      expect(notice()).not.toBeNull();
      expect(assign).not.toHaveBeenCalled();
    });

    it('loads the target page in full when the line is empty', async () => {
      await create();

      missingPart();

      await vi.waitFor(() => expect(assign).toHaveBeenCalledExactlyOnceWith(`${ORIGIN}/notes`));
      expect(notice()).toBeNull();
    });
  });

  it('reads the thread once when it appears', async () => {
    await create([{ id: 'a', role: 'User', content: 'Earlier', createdUtc: '2026-12-02T08:00:00Z' }]);

    expect(turns.messages().map((line) => line.content)).toEqual(['Earlier']);
    expect(turns.overlayOpen()).toBe(false);
  });

  describe('start greeting', () => {
    const SHORT = startGreetingOf({ kind: 'Short' });
    const bubble = (): HTMLElement | null => host.querySelector('#assistant-greeting');

    it('asks once when the bar appears, with the interface language, and shows nothing when it is switched off (204)', async () => {
      await create();

      expect(welcomeBody).toEqual({ language: 'en' });
      expect(bubble()).toBeNull();
    });

    it('shows the bubble above the row, as a status, and keeps the buttons of the bar as they are', async () => {
      await create([], SHORT);

      expect(bubble()?.textContent).toContain('Welcome back.');
      expect(host.querySelector('[role="status"] #assistant-greeting')).not.toBeNull();
      expect(host.querySelector('#assistant-input')).not.toBeNull();
    });

    it('closes with the close icon and gives the focus back to the field', async () => {
      await create([], SHORT);

      (host.querySelector('#assistant-greeting-close') as HTMLButtonElement).click();
      await settle(fixture);

      expect(bubble()).toBeNull();
      expect(document.activeElement).toBe(input());
    });

    it('closes on Esc and keeps the overlay as it was', async () => {
      await create([], SHORT);

      await press('Escape');

      expect(bubble()).toBeNull();
    });

    it('closes when the owner types', async () => {
      await create([], SHORT);

      typeInto(input(), 'Q');
      await settle(fixture);

      expect(bubble()).toBeNull();
    });

    it('closes when the owner pastes, because the field reports a paste as a text change too', async () => {
      await create([], SHORT);

      input().value = 'Pasted';
      input().dispatchEvent(new InputEvent('input', { inputType: 'insertFromPaste', data: 'Pasted', bubbles: true }));
      await settle(fixture);

      expect(bubble()).toBeNull();
      expect(sendButton()?.disabled).toBe(false);
    });

    it('closes when a question is asked', async () => {
      await create([], SHORT);
      typeInto(input(), 'Question');
      await settle(fixture);

      await press('Enter');

      expect(bubble()).toBeNull();
    });

    it('closes when the overlay is opened and then shows the greeting as the first line of the overlay', async () => {
      await create([{ id: 'a', role: 'User', content: 'Earlier', createdUtc: '2026-12-02T08:00:00Z' }], SHORT);

      toggle().click();
      await settle(fixture);

      expect(bubble()).toBeNull();
      const lines = Array.from(host.querySelectorAll('#assistant-log .line'));
      expect(lines.map((line) => [textOf(line.querySelector('.kc-chat-role')), textOf(line.querySelector('.line-text'))])).toEqual([
        ['Assistant', 'Welcome back.'],
        ['You', 'Earlier'],
      ]);
      expect(host.querySelector('#assistant-greeting-line')).toBe(lines[0]);
    });

    it('does not put the greeting into the thread, so it is neither stored nor deleted with it', async () => {
      await create([], SHORT);

      expect(turns.messages()).toEqual([]);
    });

    it('forgets the greeting when the bar goes away, and does not ask again for the next sign-in of this page view', async () => {
      await create([], SHORT);
      const greeting = TestBed.inject(StartGreetingService);

      fixture.destroy();

      expect(greeting.text()).toBeNull();
      expect(greeting.bubbleOpen()).toBe(false);
    });
  });

  it('has a labelled field and icon commands with a label and no text', async () => {
    await create();

    expect(input().getAttribute('aria-label')).toBe('Question to the assistant');
    expect(input().placeholder).toBe('Ask about your notes, accounts or token budget');
    expect(input().maxLength).toBe(2000);
    const buttons = Array.from(host.querySelectorAll('button'));
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual([GRIP_LABEL, COLLAPSE_LABEL, 'Speech input is not available', 'Send', 'Show or hide conversation']);
    expect(buttons.map((button) => button.getAttribute('title'))).toEqual([GRIP_LABEL, COLLAPSE_LABEL, 'Speech input is not available', 'Send', 'Show or hide conversation']);
    expect(buttons.map((button) => textOf(button))).toEqual(['', '', '', '', '']);
    expect(buttons.every((button) => button.querySelector('svg') !== null)).toBe(true);
  });

  it('keeps the send icon off while the field is empty', async () => {
    await create();
    expect(sendButton()?.disabled).toBe(true);

    typeInto(input(), '   ');
    await settle(fixture);
    expect(sendButton()?.disabled).toBe(true);

    typeInto(input(), 'Open notes?');
    await settle(fixture);
    expect(sendButton()?.disabled).toBe(false);
  });

  it('sends the question on Enter, empties the field and opens the overlay with the thread', async () => {
    await create();
    typeInto(input(), 'What did Anna want?');
    await settle(fixture);

    await press('Enter');

    expect(open).toHaveBeenCalledWith('What did Anna want?', expect.any(AbortSignal), {
      confirmsPendingId: null,
      language: expect.any(String),
      setupHelp: false,
    });
    expect(input().value).toBe('');
    expect(turns.overlayOpen()).toBe(true);
    expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
    expect(Array.from(host.querySelectorAll('.line-text')).map((element) => element.textContent)).toEqual(['What did Anna want?', 'Answer']);
  });

  it('sends with the send icon too', async () => {
    await create();
    typeInto(input(), 'Budget?');
    await settle(fixture);

    sendButton()?.click();
    await settle(fixture);

    expect(open).toHaveBeenCalledTimes(1);
  });

  it('does not send on Enter of an input method composition, nor an empty field', async () => {
    await create();
    typeInto(input(), 'text');
    await settle(fixture);

    await press('Enter', input(), { isComposing: true });
    expect(open).not.toHaveBeenCalled();

    typeInto(input(), '');
    await settle(fixture);
    await press('Enter');
    expect(open).not.toHaveBeenCalled();
  });

  it('swaps send for stop while a turn runs, and stop ends the turn', async () => {
    await create();
    typeInto(input(), 'Question');
    await settle(fixture);
    await press('Enter');

    expect(sendButton()).toBeNull();
    expect(stopButton()?.getAttribute('aria-label')).toBe('Stop');
    expect(textOf(stopButton())).toBe('');

    stopButton()?.click();
    await settle(fixture);

    expect(turns.running()).toBe(false);
    expect(stopButton()).toBeNull();
    expect(sendButton()).not.toBeNull();
  });

  it('shows and hides the overlay with the toggle icon and hides it with Esc', async () => {
    await create();

    toggle().click();
    await settle(fixture);
    expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
    expect(toggle().getAttribute('aria-label')).toBe('Show or hide conversation');
    expect(toggle().getAttribute('aria-expanded')).toBe('true');
    expect(toggle().hasAttribute('aria-pressed')).toBe(false);

    await press('Escape');
    expect(host.querySelector('app-assistant-transcript')).toBeNull();
    expect(toggle().getAttribute('aria-label')).toBe('Show or hide conversation');
    expect(toggle().getAttribute('aria-expanded')).toBe('false');

    toggle().click();
    await settle(fixture);
    await press('Escape', host.querySelector('.kc-panel-close') as Element);
    expect(host.querySelector('app-assistant-transcript')).toBeNull();

    toggle().click();
    await settle(fixture);
    (host.querySelector('.kc-panel-close') as HTMLButtonElement).click();
    await settle(fixture);
    expect(host.querySelector('app-assistant-transcript')).toBeNull();
  });

  it('reads the state of the voice once when it appears', async () => {
    await create();

    expect(speech.refresh).toHaveBeenCalledTimes(1);
  });

  it('prepares the speech in the click handler itself, before the question goes out', async () => {
    await create();
    typeInto(input(), 'Question');
    await settle(fixture);

    sendButton()?.click();

    expect(speech.prepare).toHaveBeenCalledTimes(1);
    await settle(fixture);
    expect(speech.prepare.mock.invocationCallOrder[0]).toBeLessThan(open.mock.invocationCallOrder[0]);
  });

  it('prepares the speech on Enter too, and not when nothing is sent', async () => {
    await create();
    await press('Enter');
    expect(speech.prepare).not.toHaveBeenCalled();

    typeInto(input(), 'Question');
    await settle(fixture);
    await press('Enter');
    expect(speech.prepare).toHaveBeenCalledTimes(1);
  });

  it('shows a stop icon with the label of the computer-generated voice only while the answer is spoken, and it ends the speech', async () => {
    await create();
    expect(host.querySelector('#assistant-speech-stop')).toBeNull();

    speech.speaking.set(true);
    await settle(fixture);
    const stopSpeaking = host.querySelector('#assistant-speech-stop') as HTMLButtonElement;

    expect(stopSpeaking.getAttribute('aria-label')).toBe('Computer-generated voice: stop reading aloud');
    expect(textOf(stopSpeaking)).toBe('');
    expect(stopSpeaking.querySelector('svg')).not.toBeNull();

    stopSpeaking.click();
    expect(speech.stop).toHaveBeenCalledTimes(1);
  });

  describe('microphone', () => {
    const micButton = (): HTMLButtonElement | null => host.querySelector(BAR_FRAME.microphone);
    const hint = (): HTMLElement | null => host.querySelector('#assistant-microphone-hint');
    const unreachableHint = (): HTMLElement | null => host.querySelector('#assistant-microphone-unreachable');
    const storeSpeech = (key: string, value: string): void => globalThis.localStorage.setItem(`${AUDITUS_STORAGE_PREFIX}${key}`, value);
    const rememberTalkMode = (): void => storeSpeech(SpeechStorageKeys.TALK_MODE, TALK_MODE_ON);
    const startRecording = async (): Promise<void> => {
      mic.toggle();
      await flush();
    };
    const answerRecognition = async (text: string, correction: 'corrected' | 'uncorrected-timeout', beforeCleanup?: string): Promise<void> => {
      const request = api.transcriptions.at(-1);
      request?.answer.next({ text, correction, beforeCleanup });
      request?.answer.complete();
      await flush();
    };
    const dictate = async (text: string, correction: 'corrected' | 'uncorrected-timeout' = 'corrected', beforeCleanup?: string): Promise<void> => {
      await startRecording();
      mic.toggle();
      await flush();
      await answerRecognition(text, correction, beforeCleanup);
    };
    const pressSpace = (type: 'keydown' | 'keyup'): KeyboardEvent => {
      const event = new KeyboardEvent(type, { key: TalkKey.KEY, bubbles: true, cancelable: true });
      input().dispatchEvent(event);
      return event;
    };

    it('asks for the state of the recognition once when it appears and offers no microphone while it is not ready', async () => {
      const status = vi.spyOn(api, 'status');

      await create();

      expect(status).toHaveBeenCalledTimes(1);
      expect(micButton()?.getAttribute('aria-disabled')).toBe('true');
      expect(unreachableHint()).toBeNull();
    });

    it('asks again when the window gets the focus and when the speech settings were changed', async () => {
      const status = vi.spyOn(api, 'status');
      await create();

      globalThis.dispatchEvent(new Event('focus'));
      await settle(fixture);
      expect(status).toHaveBeenCalledTimes(2);

      TestBed.inject(SpeechSettingsRevisionService).changed();
      await settle(fixture);
      expect(status).toHaveBeenCalledTimes(3);
    });

    it('offers an icon command with a translated label and no text once the recognition is ready', async () => {
      await create();
      await recognitionReady();

      expect(micButton()?.getAttribute('aria-label')).toBe('Talk mode off');
      expect(textOf(micButton())).toBe('');
      expect(micButton()?.querySelector('svg')).not.toBeNull();
    });

    it('switches the talk mode on with a click, shows it in the attention tone with its own label and a hint in the field, and moves the focus there', async () => {
      await create();
      await recognitionReady();
      expect(micButton()?.classList.contains('tone-attention')).toBe(false);

      micButton()?.click();
      await flush();

      const field = host.querySelector('#assistant-input') as HTMLInputElement;
      expect(access.probe).toHaveBeenCalledTimes(1);
      expect(mic.talkMode()).toBe(true);
      expect(capture.start).not.toHaveBeenCalled();
      expect(micButton()?.classList.contains('tone-attention')).toBe(true);
      expect(micButton()?.getAttribute('aria-label')).toBe('Talk mode on');
      expect(field.placeholder).toBe('Hold the space bar and speak, or type');
      expect(document.activeElement).toBe(field);
    });

    it('on a phone the icon records itself, offers no talk-mode switch and is not a toggle button', async () => {
      const agent = vi.spyOn(globalThis.navigator, 'userAgent', 'get').mockReturnValue(PHONE_USER_AGENT);
      try {
        await create();
        await recognitionReady();

        expect(mic.talkModeOffered).toBe(false);
        expect(micButton()?.getAttribute('aria-label')).toBe('Speak');
        expect(micButton()?.getAttribute('aria-pressed')).toBe('false');
        expect((host.querySelector('#assistant-input') as HTMLInputElement).placeholder).not.toBe('Hold the space bar and speak, or type');

        micButton()?.click();
        await flush();

        expect(capture.start).toHaveBeenCalledTimes(1);
        expect(mic.phase()).toBe('recording');
        expect(mic.talkMode()).toBe(false);
        expect(micButton()?.getAttribute('aria-label')).toBe('Stop recording');

        micButton()?.click();
        await flush();
        expect(mic.phase()).not.toBe('recording');
        expect(mic.talkMode()).toBe(false);
      } finally {
        agent.mockRestore();
      }
    });

    it('talks while the space bar is held in the talk mode, and types a space while a question is answered', async () => {
      rememberTalkMode();
      await create();
      await recognitionReady();

      expect(pressSpace('keydown').defaultPrevented).toBe(true);
      await flush();
      expect(capture.start).toHaveBeenCalledTimes(1);
      expect(mic.phase()).toBe('recording');
      pressSpace('keyup');
      await flush();
      expect(mic.phase()).toBe('idle');
      expect(api.transcriptions).toEqual([]);

      turns.running.set(true);
      await settle(fixture);
      expect(pressSpace('keydown').defaultPrevented).toBe(false);
      expect(capture.start).toHaveBeenCalledTimes(1);
      turns.running.set(false);
    });

    it('takes the held space back even when the field changed during the hold (restore always, as before the shared bar)', async () => {
      rememberTalkMode();
      await create();
      await recognitionReady();
      typeInto(input(), 'ab');
      await settle(fixture);

      expect(pressSpace('keydown').defaultPrevented).toBe(false);
      typeInto(input(), 'ab x');
      await flush();
      await new Promise((resolve) => setTimeout(resolve, TalkKey.HOLD_MS + 50));
      await flush();

      expect(input().value).toBe('ab');
      expect(mic.phase()).toBe('recording');
      pressSpace('keyup');
    });

    it('sends a recording that the space bar held long enough once the key is let go', async () => {
      rememberTalkMode();
      await create();
      await recognitionReady();

      pressSpace('keydown');
      await flush();
      await new Promise((resolve) => setTimeout(resolve, TalkKey.MIN_RECORDING_MS + 50));
      pressSpace('keyup');
      await flush();

      expect(api.transcriptions.map((request) => [request.language, request.correct])).toEqual([['en', true]]);
      await answerRecognition('Show my notes.', 'corrected');
      expect(input().value).toBe('Show my notes.');
    });

    it('shows the listening state while the speech interruption listens: its own label and the active tone, no meter', async () => {
      storeSpeech(SpeechStorageKeys.BARGE_IN, 'on');
      await create();
      await recognitionReady();
      const idleLabel = micButton()?.getAttribute('aria-label');

      playback.playing.set(true);
      fixture.detectChanges();
      await flush();

      expect(mic.listening()).toBe(true);
      expect(idleLabel).toBe('Talk mode off');
      expect(micButton()?.getAttribute('aria-label')).toBe('Listening for an interruption');
      expect(micButton()?.classList.contains('tone-active')).toBe(true);
      expect(micButton()?.getAttribute('aria-pressed')).toBe('false');
      expect(textOf(micButton())).toBe('');
      expect(host.querySelector(BAR_FRAME.level)).toBeNull();
    });

    it('shows the recording state with its own label, the active tone and a level meter', async () => {
      await create();
      await recognitionReady();
      await startRecording();
      capture.lit(4);
      await settle(fixture);

      expect(micButton()?.getAttribute('aria-label')).toBe('Stop recording');
      expect(micButton()?.classList.contains('tone-active')).toBe(true);
      const meter = host.querySelector(BAR_FRAME.level) as HTMLElement;
      expect(meter.getAttribute('role')).toBe('meter');
      expect(meter.getAttribute('aria-valuenow')).toBe('4');
      expect(meter.getAttribute('aria-label')).toBe('Microphone level');
      expect(meter.querySelectorAll(`${BAR_FRAME.levelBar}.lit`)).toHaveLength(4);
      expect(meter.querySelectorAll(BAR_FRAME.levelBar)).toHaveLength(10);
      expect(micButton()?.disabled).toBe(false);
    });

    it('shows a spinner with its own label and aria-busy while the permission is asked and while the audio is sent, and a click is ignored', async () => {
      await create();
      await recognitionReady();
      const letGo = capture.opening();

      mic.toggle();
      await flush();
      expect(mic.phase()).toBe('starting');
      expect(micButton()?.getAttribute('aria-label')).toBe('Starting the microphone');
      expect(micButton()?.getAttribute('aria-busy')).toBe('true');
      expect(micButton()?.querySelector('.fa-spin')).not.toBeNull();
      micButton()?.click();
      await flush();
      expect(mic.phase()).toBe('starting');
      expect(mic.talkMode()).toBe(false);
      expect(capture.start).toHaveBeenCalledTimes(1);

      letGo();
      await flush();
      expect(mic.phase()).toBe('recording');
      mic.toggle();
      await flush();
      expect(mic.phase()).toBe('sending');
      expect(micButton()?.getAttribute('aria-label')).toBe('Recognising speech');
      expect(micButton()?.getAttribute('aria-busy')).toBe('true');
      expect(micButton()?.querySelector('.fa-spin')).not.toBeNull();
      micButton()?.click();
      await flush();
      expect(mic.phase()).toBe('sending');
      expect(mic.talkMode()).toBe(false);
    });

    it('locks the microphone while an answer runs: aria-disabled, a click does nothing and the talk mode stays, and it works again afterwards', async () => {
      await create();
      await recognitionReady();
      turns.running.set(true);
      await settle(fixture);

      expect(micButton()?.getAttribute('aria-disabled')).toBe('true');
      micButton()?.click();
      await flush();

      expect(mic.talkMode()).toBe(false);
      expect(micButton()?.getAttribute('aria-label')).toBe('Talk mode off');
      expect(mic.phase()).toBe('idle');
      expect(document.activeElement).not.toBe(input());

      turns.running.set(false);
      await settle(fixture);

      expect(micButton()?.hasAttribute('aria-disabled')).toBe(false);
      micButton()?.click();
      await flush();
      expect(mic.talkMode()).toBe(true);
    });

    it('does not lock the microphone while no answer runs', async () => {
      await create();
      await recognitionReady();

      expect(micButton()?.hasAttribute('aria-disabled')).toBe(false);
    });

    it('stays usable for a recording that an interruption started while the answer still runs, so a click ends it', async () => {
      await create();
      await recognitionReady();
      await startRecording();
      turns.running.set(true);
      await settle(fixture);

      expect(micButton()?.hasAttribute('aria-disabled')).toBe(false);
      micButton()?.click();
      await flush();
      expect(mic.phase()).toBe('sending');
      turns.running.set(false);
    });

    it('puts the recognised text into the field behind what was typed, cut to the limit, and moves the focus there', async () => {
      await create();
      await recognitionReady();
      typeInto(input(), 'Open notes?');
      await settle(fixture);

      await dictate('and the budget');
      expect(input().value).toBe('Open notes? and the budget');
      expect(document.activeElement).toBe(input());

      mic.transcripts.next({ text: 'x'.repeat(3000), beforeCleanup: null, correction: 'corrected' });
      await settle(fixture);
      expect(input().value).toHaveLength(2000);
      expect(open).not.toHaveBeenCalled();
      expect(originalButton()).toBeNull();
    });

    it('puts the focus in the field after a dictation that leaves the text unchanged, without a further render', async () => {
      await create();
      await recognitionReady();
      fixture.autoDetectChanges();
      typeInto(input(), 'x'.repeat(2000));
      await settle(fixture);
      (document.activeElement as HTMLElement | null)?.blur();
      expect(document.activeElement).not.toBe(input());

      TestBed.inject(NgZone).run(() => mic.transcripts.next({ text: 'more', beforeCleanup: null, correction: 'corrected' }));
      await new Promise((resolve) => setTimeout(resolve));

      expect(input().value).toHaveLength(2000);
      expect(document.activeElement).toBe(input());
    });

    it('hands the correction outcome of the recording on with the text and keeps it as the state of the microphone', async () => {
      await create();
      await recognitionReady();
      const taken: string[] = [];
      mic.transcripts.subscribe((spoken) => taken.push(`${spoken.text}|${spoken.correction}`));

      await dictate('zeig mir die notizen', 'uncorrected-timeout');

      expect(taken).toEqual(['zeig mir die notizen|uncorrected-timeout']);
      expect(mic.lastCorrection()).toBe('uncorrected-timeout');
      expect(mic.uncorrected()).toBe(true);
    });

    it('resets the correction state of the microphone once the text was sent, and shows the mark of the frame only until then', async () => {
      await create();
      await recognitionReady();
      await dictate('zeig mir die notizen', 'uncorrected-timeout');
      expect(mic.uncorrected()).toBe(true);
      expect(textOf(host.querySelector(BAR_FRAME.uncorrectedMark))).toBe('Not corrected');

      sendButton()?.click();
      await settle(fixture);

      expect(mic.lastCorrection()).toBeNull();
      expect(mic.uncorrected()).toBe(false);
      expect(host.querySelector(BAR_FRAME.uncorrectedMark)).toBeNull();
      turns.running.set(false);
    });

    it('keeps the correction state while nothing was sent', async () => {
      await create();
      await recognitionReady();
      await dictate('zeig mir die notizen', 'uncorrected-timeout');

      typeInto(input(), 'zeig mir die notizen und');
      await settle(fixture);

      expect(mic.uncorrected()).toBe(true);
    });

    it('keeps the mark "Not corrected" when the owner pastes', async () => {
      await create();
      await recognitionReady();
      await dictate('zeig mir die notizen', 'uncorrected-timeout');

      input().value = 'zeig mir die notizen und mehr';
      input().dispatchEvent(new InputEvent('input', { inputType: 'insertFromPaste', data: ' und mehr', bubbles: true }));
      await settle(fixture);

      expect(mic.uncorrected()).toBe(true);
      expect(textOf(host.querySelector(BAR_FRAME.uncorrectedMark))).toBe('Not corrected');
    });

    it('offers the text before the smoothing as an icon command and puts it into the field behind what was typed', async () => {
      await create();
      await recognitionReady();
      typeInto(input(), 'Note:');
      await settle(fixture);

      await dictate('Zeig mir die Notizen.', 'corrected', 'Ähm, zeig mir die Notizen.');

      expect(input().value).toBe('Note: Zeig mir die Notizen.');
      const button = originalButton();
      expect(button?.getAttribute('aria-label')).toBe('Insert original (text before smoothing)');
      expect(button?.querySelector('fa-icon')).not.toBeNull();

      button?.click();
      await settle(fixture);

      expect(input().value).toBe('Note: Ähm, zeig mir die Notizen.');
      expect(originalButton()).toBeNull();
      expect(document.activeElement).toBe(input());
      expect(open).not.toHaveBeenCalled();
    });

    it('stops offering the original once the field was changed, and offers it again when the change is undone', async () => {
      await create();
      mic.transcripts.next({ text: 'Zeig mir die Notizen.', beforeCleanup: 'Ähm, zeig mir die Notizen.', correction: 'corrected' });
      await settle(fixture);

      typeInto(input(), 'Zeig mir die Notizen. Danke');
      await settle(fixture);
      expect(originalButton()).toBeNull();

      typeInto(input(), 'Zeig mir die Notizen.');
      await settle(fixture);
      expect(originalButton()).not.toBeNull();
    });

    it('stops offering the original once the text was sent, and a later recording without smoothing offers nothing', async () => {
      await create();
      mic.transcripts.next({ text: 'Zeig mir die Notizen.', beforeCleanup: 'Ähm, zeig mir die Notizen.', correction: 'corrected' });
      await settle(fixture);

      sendButton()?.click();
      await settle(fixture);
      expect(originalButton()).toBeNull();
      turns.running.set(false);

      mic.transcripts.next({ text: 'Zeig mir die Notizen.', beforeCleanup: null, correction: 'corrected' });
      await settle(fixture);
      expect(originalButton()).toBeNull();
    });

    it('shows the hint or failure text of the microphone and clears it when the owner types', async () => {
      await create();
      await recognitionReady();
      await dictate('   ');

      expect(textOf(hint())).toBe('Nothing was recognised. Speak again or type the question.');
      expect(hint()?.closest('.kc-bar-row')).toBeNull();

      typeInto(input(), 'a');
      await settle(fixture);
      expect(mic.messageKey()).toBeNull();
      expect(hint()).toBeNull();
    });

    it('clears the hint of the microphone when the owner pastes', async () => {
      await create();
      await recognitionReady();
      await dictate('   ');
      expect(hint()).not.toBeNull();

      input().value = 'Pasted';
      input().dispatchEvent(new InputEvent('input', { inputType: 'insertFromPaste', data: 'Pasted', bubbles: true }));
      await settle(fixture);

      expect(mic.messageKey()).toBeNull();
      expect(hint()).toBeNull();
    });

    it('names the missing microphone in the hint of the microphone', async () => {
      storeSpeech(SpeechStorageKeys.AUDIO_INPUT_DEVICE, 'usb-microphone');
      storeSpeech(SpeechStorageKeys.AUDIO_INPUT_LABEL, 'LH-97D LED');
      await create();
      await recognitionReady();
      capture.start.mockResolvedValueOnce('no-device');

      await startRecording();

      expect(textOf(hint())).toBe('Your chosen microphone "LH-97D LED" is not connected. Until it is back, Auditus uses the system default.');
    });

    describe('the local speech service does not answer', () => {
      beforeEach(() => {
        api.statusValue = { engine: 'LocalStt', ready: false, reason: SpeechReason.UNREACHABLE, chosenModel: 'NotNeeded' };
      });

      it('says it and offers the speech settings, with the texts the library brings along', async () => {
        await create();
        await vi.waitFor(() => {
          fixture.detectChanges();
          expect(textOf(unreachableHint()?.querySelector('p') ?? null)).not.toBe('');
        });

        expect(textOf(unreachableHint()?.querySelector('p') ?? null)).toBe(
          'Speech recognition is not answering. You can keep typing. Open speech settings',
        );
        expect(textOf(unreachableHint()?.querySelector('button') ?? null)).toBe('Open speech settings');
      });

      it('shows the hint of the library in the place of the microphone text and offers the model choice, without switching anything by itself', async () => {
        await create();

        expect(mic.localUnreachable()).toBe(true);
        expect(unreachableHint()?.tagName).toBe('KC-SPEECH-LOCAL-UNREACHABLE-HINT');
        expect(unreachableHint()?.closest('.kc-bar-row')).toBeNull();
        expect(hint()).toBeNull();
        expect(micButton()?.getAttribute('aria-disabled')).toBe('true');

        unreachableHint()?.querySelector<HTMLButtonElement>('button')?.click();

        expect(opened).toBe(1);
        expect(api.transcriptions).toEqual([]);
        expect(mic.talkMode()).toBe(false);
      });

      it('drops the hint once the status says the recognition is ready again', async () => {
        await create();
        api.statusValue = READY_SPEECH;

        globalThis.dispatchEvent(new Event('focus'));
        await flush();

        expect(unreachableHint()).toBeNull();
        expect(micButton()).not.toBeNull();
      });
    });

    it('lets Esc cancel a recording and only then hides the overlay', async () => {
      await create();
      await recognitionReady();
      turns.overlayOpen.set(true);
      await startRecording();

      await press('Escape');
      expect(mic.phase()).toBe('idle');
      expect(capture.release).toHaveBeenCalledTimes(1);
      expect(api.transcriptions).toEqual([]);
      expect(turns.overlayOpen()).toBe(true);

      await press('Escape');
      expect(turns.overlayOpen()).toBe(false);
    });

    it('cancels the recording when it goes away', async () => {
      await create();
      await recognitionReady();
      await startRecording();

      fixture.destroy();

      expect(mic.phase()).toBe('idle');
      expect(capture.release).toHaveBeenCalled();
    });
  });

  describe('collapse to the round icon', () => {
    it('folds to a circle that shows the icon of the listening role', async () => {
      await create();

      collapseButton().click();
      await settle(fixture);

      expect(roundButton()?.querySelector('kc-icon-ear')).not.toBeNull();
    });

    it("shows the field and the frame's angle-right command to fold it while the bar is open, with a label and a tooltip", async () => {
      await create();

      expect(input()).not.toBeNull();
      expect(roundButton()).toBeNull();
      expect(collapseButton().getAttribute('aria-label')).toBe(COLLAPSE_LABEL);
      expect(collapseButton().getAttribute('title')).toBe(COLLAPSE_LABEL);
      expect(collapseButton().disabled).toBe(false);
      expect(textOf(collapseButton())).toBe('');
      expect(collapseButton().querySelector('svg[data-icon="angle-right"]')).not.toBeNull();
      expect(collapseButton().querySelector('svg[data-icon="robot"]')).toBeNull();
    });

    it('gives the fold command aria-expanded and aria-controls of the row, and the conversation toggle aria-expanded and aria-controls of the transcript', async () => {
      await create();

      expect(collapseButton().getAttribute('aria-expanded')).toBe('true');
      expect(collapseButton().getAttribute('aria-controls')).toBe(host.querySelector(BAR_FRAME.row)?.id);
      expect(toggle().getAttribute('aria-expanded')).toBe('false');
      expect(toggle().hasAttribute('aria-controls')).toBe(false);

      toggle().click();
      await settle(fixture);

      const transcript = host.querySelector('app-assistant-transcript');
      expect(transcript).not.toBeNull();
      expect(transcript?.id).not.toBe('');
      expect(toggle().getAttribute('aria-expanded')).toBe('true');
      expect(toggle().getAttribute('aria-controls')).toBe(transcript?.id);
      for (const command of [collapseButton(), toggle()]) {
        expect(command.hasAttribute('aria-pressed')).toBe(false);
      }
    });

    it('folds to only the round button with the ear, stores that and keeps the typed text for the next unfolding', async () => {
      await create();
      typeInto(input(), 'Half a question');
      await settle(fixture);

      collapseButton().click();
      await settle(fixture);

      expect(host.querySelectorAll('button').length).toBe(1);
      expect(input()).toBeNull();
      expect(host.querySelector(BAR_FRAME.grip)).toBeNull();
      expect(roundButton()?.getAttribute('aria-label')).toBe(EXPAND_LABEL);
      expect(roundButton()?.getAttribute('title')).toBe(EXPAND_LABEL);
      expect(roundButton()?.getAttribute('aria-expanded')).toBe('false');
      expect(roundButton()?.querySelector('kc-icon-ear')).not.toBeNull();
      expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBe('collapsed');

      roundButton()?.click();
      await settle(fixture);

      expect(input().value).toBe('Half a question');
    });

    it('puts the focus on the round button when it folds, so a keyboard user does not lose the place', async () => {
      await create();

      collapseButton().click();
      await settle(fixture);

      expect(document.activeElement).toBe(roundButton());
    });

    it('unfolds with a click on the round button and puts the focus into the field', async () => {
      await create();
      collapseButton().click();
      await settle(fixture);

      roundButton()?.click();
      await settle(fixture);

      expect(roundButton()).toBeNull();
      expect(document.activeElement).toBe(input());
      expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
    });

    it('closes the overlay and the greeting, ends a spoken reply and drops a listening microphone when it folds', async () => {
      await create([], startGreetingOf({ kind: 'Short' }));
      toggle().click();
      await settle(fixture);
      expect(turns.overlayOpen()).toBe(true);

      const cancel = vi.spyOn(mic, 'cancel');

      collapseButton().click();
      await settle(fixture);

      expect(turns.overlayOpen()).toBe(false);
      expect(host.querySelector('app-assistant-transcript')).toBeNull();
      expect(host.querySelector('#assistant-greeting')).toBeNull();
      expect(speech.stop).toHaveBeenCalled();
      expect(cancel).toHaveBeenCalled();
    });

    it('unfolds by itself when another part of the page asks the assistant a question, so the answer is not hidden', async () => {
      await create();
      collapseButton().click();
      await settle(fixture);
      expect(roundButton()).not.toBeNull();

      void turns.send('Asked by a card on the page');
      await settle(fixture);

      expect(roundButton()).toBeNull();
      expect(input()).not.toBeNull();
      expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
      expect(stopButton()).not.toBeNull();
      expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
    });

    it('starts folded when the browser has stored that, without asking for the greeting', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, 'collapsed');

      await create([], null, false);

      expect(input()).toBeNull();
      expect(roundButton()).not.toBeNull();
      expect(host.querySelectorAll('button').length).toBe(1);
    });

    it('starts the channel guide also while folded, so a navigate request of the assistant is never lost', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, 'collapsed');

      await create([], null, false);

      expect((turns as unknown as { navigationRequests: Subject<unknown> }).navigationRequests.observed).toBe(true);
    });

    it('starts open when nothing is stored, and ignores any other stored value', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, 'yes');

      await create();

      expect(input()).not.toBeNull();
      expect(roundButton()).toBeNull();
    });

    it('cannot fold while a recording runs, the permission is asked or the audio is sent, and says so with disabled', async () => {
      await create();
      await recognitionReady();
      const letGo = capture.opening();
      const reach: Record<'starting' | 'recording' | 'sending', () => void> = {
        starting: () => mic.toggle(),
        recording: letGo,
        sending: () => mic.toggle(),
      };

      for (const phase of ['starting', 'recording', 'sending'] as const) {
        reach[phase]();
        await flush();
        expect(mic.phase()).toBe(phase);
        expect(collapseButton().disabled).toBe(true);
        collapseButton().click();
        await settle(fixture);
        expect(roundButton()).toBeNull();
        expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
      }

      api.transcriptions.at(-1)?.answer.next({ text: '', correction: 'corrected' });
      await flush();
      expect(mic.phase()).toBe('idle');
      expect(collapseButton().disabled).toBe(false);
    });

    it('cannot fold while a question is answered, and can again afterwards', async () => {
      await create();
      typeInto(input(), 'Question');
      await settle(fixture);
      await press('Enter');

      expect(turns.running()).toBe(true);
      expect(collapseButton().disabled).toBe(true);
      collapseButton().click();
      await settle(fixture);
      expect(input()).not.toBeNull();

      stopButton()?.click();
      await settle(fixture);

      expect(collapseButton().disabled).toBe(false);
    });

    it('refuses to fold in the handler itself even when the button is forced', async () => {
      await create();
      await recognitionReady();
      mic.toggle();
      await flush();
      expect(mic.phase()).toBe('recording');
      collapseButton().disabled = false;

      collapseButton().click();
      await settle(fixture);

      expect(input()).not.toBeNull();
      expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
    });
  });

  it('ends the speech when it goes away', async () => {
    await create();

    fixture.destroy();

    expect(speech.stop).toHaveBeenCalled();
  });

  it('forgets the thread when it goes away', async () => {
    await create();
    turns.messages.set([{ key: '1', role: 'User', content: 'Secret question', createdUtc: '2026-12-09T08:30:00Z' }]);
    turns.overlayOpen.set(true);

    fixture.destroy();

    expect(turns.messages()).toEqual([]);
    expect(turns.overlayOpen()).toBe(false);
  });

  describe('position', () => {
    const grip = (): HTMLButtonElement => host.querySelector(BAR_FRAME.grip) as HTMLButtonElement;
    const shift = (): { x: number; y: number } => {
      const match = TRANSLATION.exec(host.style.transform);
      return match === null ? { x: 0, y: 0 } : { x: Number(match[1]), y: Number(match[2]) };
    };
    const pointer = (type: string, target: Element, clientX: number, clientY: number, init: PointerEventInit = {}): void => {
      const pressed = type === 'pointerdown' || type === 'pointermove' ? 1 : 0;
      target.dispatchEvent(new PointerEvent(type, { pointerId: 1, pointerType: 'mouse', button: 0, buttons: pressed, bubbles: true, cancelable: true, clientX, clientY, ...init }));
    };
    const drag = (target: Element, from: [number, number], to: [number, number]): void => {
      pointer('pointerdown', target, from[0], from[1]);
      pointer('pointermove', target, to[0], to[1]);
      pointer('pointerup', target, to[0], to[1]);
    };
    const stored = (): string | null => globalThis.localStorage.getItem(OFFSET_KEY);
    const resize = (width: number, height: number): void => {
      Object.defineProperty(globalThis, 'innerWidth', { value: width, configurable: true, writable: true });
      Object.defineProperty(globalThis, 'innerHeight', { value: height, configurable: true, writable: true });
      globalThis.dispatchEvent(new Event('resize'));
    };

    let main: HTMLElement;
    let mainTop = HEADER_HEIGHT;
    let grown = 0;

    beforeEach(() => {
      resize(VIEWPORT.width, VIEWPORT.height);
      mainTop = HEADER_HEIGHT;
      grown = 0;
      main = document.createElement('main');
      main.id = 'main-content';
      document.body.appendChild(main);
      vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
        const isRow = this.classList.contains('kc-bar-row');
        const isBubble = this.classList.contains('bar-bubble');
        const applied = isRow || isBubble ? shift() : { x: 0, y: 0 };
        const row = isRow
          ? DEFAULT_ROW
          : isBubble
            ? DEFAULT_BUBBLE
            : this === main
            ? { left: RAIL_WIDTH, top: mainTop, right: globalThis.innerWidth, bottom: globalThis.innerHeight - FOOTER_HEIGHT }
            : { left: 0, top: 0, right: 0, bottom: 0 };
        return {
          ...row,
          left: row.left + applied.x,
          right: row.right + applied.x,
          top: row.top + applied.y - (isRow ? grown : 0),
          bottom: row.bottom + applied.y,
          width: row.right - row.left,
          height: row.bottom - row.top,
          x: row.left + applied.x,
          y: row.top + applied.y,
          toJSON: () => ({}),
        } as DOMRect;
      });
    });

    afterEach(() => {
      vi.restoreAllMocks();
      main.remove();
      resize(1024, 768);
    });

    const createWithGrip = async (): Promise<void> => {
      await create();
      grip().setPointerCapture = vi.fn();
    };

    it('has a focusable grip with a label and a tooltip that is a button, not a text', async () => {
      await createWithGrip();

      expect(grip().tagName).toBe('BUTTON');
      expect(grip().tabIndex).toBe(0);
      expect(grip().getAttribute('aria-label')).toBe(GRIP_LABEL);
      expect(grip().getAttribute('title')).toBe(GRIP_LABEL);
      expect(textOf(host.querySelector(`#${grip().getAttribute('aria-describedby')}`))).toBe(GRIP_HINT);
      expect(textOf(grip())).toBe('');
      expect(grip().querySelector('svg')).not.toBeNull();
    });

    it('announces the keys of the grip: aria-keyshortcuts and a hint that names the arrow keys and Home', async () => {
      await createWithGrip();

      expect(grip().getAttribute('aria-keyshortcuts')).toBe('ArrowLeft ArrowRight ArrowUp ArrowDown Home');
      expect(textOf(host.querySelector(`#${grip().getAttribute('aria-describedby')}`))).toMatch(/arrow keys.*home/i);
    });

    it('keeps a bar that stands at the top inside the page when a long text lets it grow upwards', async () => {
      await createWithGrip();
      drag(grip(), [400, 700], [400, -2000]);
      const top = (): number => host.querySelector('.kc-bar-row')!.getBoundingClientRect().top;
      expect(top()).toBe(HEADER_HEIGHT);

      const kept = stored();
      grown = 100;
      input().value = 'A long text';
      input().dispatchEvent(new InputEvent('input', { inputType: 'insertText', data: 'A long text', bubbles: true }));
      await settle(fixture);
      expect(top()).toBe(HEADER_HEIGHT);
      expect(stored()).toEqual(kept);

      grown = 0;
      input().value = '';
      input().dispatchEvent(new InputEvent('input', { inputType: 'deleteContentBackward', bubbles: true }));
      await settle(fixture);
      expect(top()).toBe(HEADER_HEIGHT);
    });

    it('starts at the default place and stores nothing', async () => {
      await createWithGrip();

      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();
    });

    it('measures the drag from the pointerdown of the same press, which it must cancel anyway, and stores the place when the pointer is let go', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 400, 700);
      expect(grip().setPointerCapture).toHaveBeenCalledWith(1);
      pointer('pointermove', grip(), 450, 600);
      expect(shift()).toEqual({ x: 50, y: -100 });
      expect(stored()).toBeNull();
      pointer('pointerup', grip(), 450, 600);

      expect(stored()).toBe('50,-100');
    });

    it('works with a finger and a pen too', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0, { pointerType: 'touch' });
      pointer('pointermove', grip(), 20, -30, { pointerType: 'touch' });
      pointer('pointerup', grip(), 20, -30, { pointerType: 'touch' });
      expect(shift()).toEqual({ x: 20, y: -30 });

      pointer('pointerdown', grip(), 0, 0, { pointerType: 'pen' });
      pointer('pointermove', grip(), 5, 5, { pointerType: 'pen' });
      pointer('pointerup', grip(), 5, 5, { pointerType: 'pen' });
      expect(shift()).toEqual({ x: 25, y: -25 });
    });

    it('never leaves the viewport while dragging', async () => {
      await createWithGrip();

      drag(grip(), [0, 0], [5000, 5000]);
      expect(shift()).toEqual({ x: 100, y: 16 });

      drag(grip(), [0, 0], [-9000, -9000]);
      expect(shift()).toEqual({ x: 0, y: -635 });
      expect(stored()).toBe('0,-635');
    });

    it('ignores another pointer and a secondary mouse button', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0, { button: 2 });
      pointer('pointermove', grip(), 50, 50);
      expect(shift()).toEqual({ x: 0, y: 0 });

      pointer('pointerdown', grip(), 0, 0);
      pointer('pointermove', grip(), 50, 50, { pointerId: 2 });
      pointer('pointerup', grip(), 50, 50, { pointerId: 2 });
      expect(shift()).toEqual({ x: 0, y: 0 });
      expect(stored()).toBeNull();
    });

    it('stays inside the main area: not over the rail, and not over a header with a navigation above the main area', async () => {
      mainTop = 200;
      await createWithGrip();

      drag(grip(), [0, 0], [-9000, -9000]);

      expect(shift()).toEqual({ x: 0, y: -500 });
    });

    it('tells the overlay how much room it has on its side', async () => {
      await createWithGrip();
      expect(host.style.getPropertyValue('--assistant-overlay-space')).toBe(`${DEFAULT_ROW.top - HEADER_HEIGHT}px`);

      drag(grip(), [0, 0], [0, -9000]);
      expect(host.style.getPropertyValue('--assistant-overlay-space')).toBe(`${VIEWPORT.height - FOOTER_HEIGHT - (DEFAULT_ROW.bottom - 635)}px`);
    });

    it('ends the drag and stores the place on pointercancel', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0);
      pointer('pointermove', grip(), 20, -20);
      pointer('pointercancel', grip(), 20, -20);
      expect(stored()).toBe('20,-20');
      pointer('pointermove', grip(), 60, -60);

      expect(shift()).toEqual({ x: 20, y: -20 });
    });

    it('ends the drag and stores the place when the pointer capture is lost', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0);
      pointer('pointermove', grip(), 20, -20);
      pointer('lostpointercapture', grip(), 20, -20);
      expect(stored()).toBe('20,-20');
      pointer('pointermove', grip(), 60, -60);

      expect(shift()).toEqual({ x: 20, y: -20 });
    });

    it('ends the drag when the mouse moves with no button pressed, as after a release outside the window', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0);
      pointer('pointermove', grip(), 20, -20);
      pointer('pointermove', grip(), 60, -60, { buttons: 0 });
      expect(stored()).toBe('20,-20');
      pointer('pointermove', grip(), 90, -90);

      expect(shift()).toEqual({ x: 20, y: -20 });
    });

    it('does not start a second drag while one runs', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 100, 100);
      pointer('pointerdown', grip(), 500, 500, { pointerId: 2 });
      pointer('pointermove', grip(), 120, 90);
      expect(shift()).toEqual({ x: 20, y: -10 });
      pointer('pointermove', grip(), 520, 490, { pointerId: 2 });

      expect(shift()).toEqual({ x: 20, y: -10 });
    });

    it('known gap of the shared bar: a pointer that cannot be captured still drags (the old bar did not drag)', async () => {
      await createWithGrip();
      grip().setPointerCapture = vi.fn(() => {
        throw new DOMException('gone', 'InvalidStateError');
      });

      expect(() => pointer('pointerdown', grip(), 0, 0)).not.toThrow();
      pointer('pointermove', grip(), 50, -50);

      expect(shift()).toEqual({ x: 50, y: -50 });
    });

    it('keeps the press from selecting text or moving the focus, so the drag stays a drag', async () => {
      await createWithGrip();

      const press = new PointerEvent('pointerdown', { pointerId: 1, pointerType: 'mouse', button: 0, buttons: 1, bubbles: true, cancelable: true });
      grip().dispatchEvent(press);

      expect(press.defaultPrevented).toBe(true);
    });

    it('does not cancel a press outside the grip', async () => {
      await createWithGrip();

      const press = new PointerEvent('pointerdown', { pointerId: 1, pointerType: 'mouse', button: 0, buttons: 1, bubbles: true, cancelable: true });
      input().dispatchEvent(press);

      expect(press.defaultPrevented).toBe(false);
    });

    it('moves nothing when the pointer is dragged on the text field, and the field keeps working', async () => {
      await createWithGrip();
      await recognitionReady();

      drag(input(), [0, 0], [-80, -80]);
      drag(host.querySelector(BAR_FRAME.microphone) as Element, [0, 0], [-80, -80]);
      drag(host.querySelector(BAR_FRAME.row) as Element, [0, 0], [-80, -80]);

      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();
      typeInto(input(), 'still typing');
      await settle(fixture);
      expect(input().value).toBe('still typing');
      expect(sendButton()?.disabled).toBe(false);
    });

    it("moves with the arrow keys in the frame's step and stores each place", async () => {
      await createWithGrip();

      await press('ArrowUp', grip());
      expect(shift()).toEqual({ x: 0, y: -KC_BAR_GRIP_STEP });
      await press('ArrowRight', grip());
      await press('ArrowRight', grip());
      expect(shift()).toEqual({ x: 2 * KC_BAR_GRIP_STEP, y: -KC_BAR_GRIP_STEP });
      await press('ArrowLeft', grip());
      await press('ArrowDown', grip());
      expect(shift()).toEqual({ x: KC_BAR_GRIP_STEP, y: 0 });
      expect(stored()).toBe(`${KC_BAR_GRIP_STEP},0`);
    });

    it('does not move past the edge with the arrow keys, and leaves other keys alone', async () => {
      await createWithGrip();

      for (let step = 0; step < 12; step++) await press('ArrowRight', grip());
      expect(shift().x).toBe(100);

      await press('a', grip());
      expect(shift().x).toBe(100);
    });

    it('leaves an arrow key with Ctrl, Alt or Meta alone (it does not move the bar)', async () => {
      await createWithGrip();

      for (const modifier of [{ ctrlKey: true }, { altKey: true }, { metaKey: true }]) {
        await press('ArrowRight', grip(), modifier);
      }

      expect(shift()).toEqual({ x: 0, y: 0 });
      expect(stored()).toBeNull();
    });

    it('returns to the default place with Home and with a double click, and forgets the stored place', async () => {
      await createWithGrip();
      await press('ArrowUp', grip());
      expect(stored()).toBe(`0,${-KC_BAR_GRIP_STEP}`);

      await press('Home', grip());
      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();

      await press('ArrowUp', grip());
      expect(stored()).toBe(`0,${-KC_BAR_GRIP_STEP}`);
      pointer('pointerdown', grip(), 0, 0);
      pointer('pointerup', grip(), 0, 0);
      grip().dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();
    });

    it('does not take two quick drags for a double click, and still resets on a real double click afterwards', async () => {
      await createWithGrip();

      drag(grip(), [0, 0], [30, -30]);
      drag(grip(), [30, -30], [40, -40]);
      grip().dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      expect(shift()).toEqual({ x: 40, y: -40 });
      expect(stored()).toBe('40,-40');

      grip().dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      expect(host.style.transform).toBe('');
    });

    it('takes Home right after a drag as a reset at once, with no double-click window', async () => {
      await createWithGrip();
      const clock = vi.spyOn(performance, 'now');
      clock.mockReturnValue(1000);
      drag(grip(), [0, 0], [30, -30]);
      expect(stored()).toBe('30,-30');

      clock.mockReturnValue(1000 + 1);
      await press('Home', grip());

      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();
    });

    it('is placed where it was left when it appears', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '30,-50');

      await createWithGrip();

      expect(shift()).toEqual({ x: 30, y: -50 });
    });

    it('is pulled back inside when the stored place is off screen, without losing the stored place', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '5000,-9000');

      await createWithGrip();

      expect(shift()).toEqual({ x: 100, y: -635 });
      expect(stored()).toBe('5000,-9000');
    });

    it('is clamped when the window gets smaller and returns to the chosen place when it gets larger again', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '0,0');
      await createWithGrip();
      drag(grip(), [0, 0], [0, 10]);
      expect(shift().y).toBe(10);

      resize(1000, 700);
      expect(shift().y).toBe(-84);
      expect(stored()).toBe('0,10');

      resize(1000, 800);
      expect(shift().y).toBe(10);
    });

    it('keeps the folded icon at the bottom end whatever place the full bar was moved to, and returns to that place when unfolded', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '50,-200');
      await createWithGrip();
      expect(shift()).toEqual({ x: 50, y: -200 });

      collapseButton().click();
      await settle(fixture);

      expect(roundButton()).not.toBeNull();
      expect(host.style.transform).toBe('');
      expect(stored()).toBe('50,-200');

      roundButton()?.click();
      await settle(fixture);

      expect(shift()).toEqual({ x: 50, y: -200 });
    });

    it('returns to the chosen place also when another part of the page unfolds it (the channel guide)', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '50,-200');
      await createWithGrip();
      collapseButton().click();
      await settle(fixture);
      expect(host.style.transform).toBe('');

      TestBed.inject(AssistantBarCollapseService).expand();
      await settle(fixture);

      expect(shift()).toEqual({ x: 50, y: -200 });
    });

    it('keeps the folded icon inside the main area when the window gets smaller', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, 'collapsed');
      await create([], null, false);
      expect(host.style.transform).toBe('');

      resize(800, 700);
      await settle(fixture);

      expect(shift()).toEqual({ x: -90, y: -76 });
      expect(stored()).toBeNull();

      resize(VIEWPORT.width, VIEWPORT.height);
      expect(host.style.transform).toBe('');
    });

    it('opens the overlay above the row at the bottom and below it near the top', async () => {
      await createWithGrip();
      toggle().click();
      await settle(fixture);
      expect(host.querySelector('app-assistant-transcript')?.classList.contains('bar-transcript-below')).toBe(false);

      const clock = vi.spyOn(performance, 'now');
      clock.mockReturnValue(1000);
      drag(grip(), [0, 0], [0, -9000]);
      await settle(fixture);
      expect(host.querySelector('app-assistant-transcript')?.classList.contains('bar-transcript-below')).toBe(true);

      clock.mockReturnValue(1000 + DOUBLE_CLICK_GUARD_MS + 1);
      await press('Home', grip());
      await settle(fixture);
      expect(host.querySelector('app-assistant-transcript')?.classList.contains('bar-transcript-below')).toBe(false);
    });
  });

  describe('a confirmation must be the own words', () => {
    const waitingCard = {
      pendingId: 'p1', logId: null, kind: 'DailyTokenLimit', state: 'pending', count: 0, notes: [], value: '0', before: '40000', canUndo: false,
    } as const;

    const enterWith = async (inputType: 'insertText' | 'insertFromPaste' | 'historyUndo'): Promise<void> => {
      await create();
      turns.messages.set([{ key: 'k', role: 'Assistant', content: '', createdUtc: '2026-01-01T00:00:00Z', action: waitingCard }]);
      if (inputType === 'insertFromPaste') input().dispatchEvent(pasteEvent('ja'));
      else input().dispatchEvent(beforeInput(inputType, inputType === 'insertText' ? 'ja' : null));
      input().value = 'ja';
      input().dispatchEvent(inputEvent(inputType, inputType === 'insertText' ? 'ja' : null));
      await settle(fixture);
      await press('Enter');
    };

    const sentWith = (): unknown => open.mock.calls[0][2];

    it('confirms with a typed "ja"', async () => {
      await enterWith('insertText');

      expect(sentWith()).toMatchObject({ confirmsPendingId: 'p1' });
    });

    it('does not confirm with a pasted "ja"', async () => {
      await enterWith('insertFromPaste');

      expect(sentWith()).toMatchObject({ confirmsPendingId: null });
    });

    it('does not confirm with a "ja" that undo brought back', async () => {
      await enterWith('historyUndo');

      expect(sentWith()).toMatchObject({ confirmsPendingId: null });
    });
  });

  describe('one of several apps in the same page', () => {
    const FRAME_MAIN = { left: RAIL_WIDTH, top: HEADER_HEIGHT, right: VIEWPORT.width, bottom: VIEWPORT.height };
    /** On the profile the frame shows the house's page and gives the app below it no height. */
    const BELOW_THE_HOUSE_PAGE = { left: RAIL_WIDTH, top: 1350, right: VIEWPORT.width, bottom: 1350 };
    const NOWHERE = { left: 0, top: 0, right: 0, bottom: 0 };
    let frame: HTMLElement;
    let other: HTMLElement;
    let onProfile: boolean;
    let own: HTMLElement;
    let watched: { readonly callback: () => void; readonly targets: Set<Element> }[];

    const mainArea = (): HTMLElement => {
      const main = document.createElement('main');
      main.id = 'main-content';
      return main;
    };
    /** The frame of the house has a main area of its own around all apps, and each app draws one more inside it. */
    const appWithMain = (): HTMLElement => {
      const app = document.createElement('div');
      app.appendChild(mainArea());
      frame.appendChild(app);
      return app;
    };
    const shift = (): { x: number; y: number } => {
      const match = TRANSLATION.exec(host.style.transform);
      return match === null ? { x: 0, y: 0 } : { x: Number(match[1]), y: Number(match[2]) };
    };
    /** What the browser does when an app is shown or hidden: the elements get or lose their size, the window keeps its own. */
    const bringToFront = async (front: HTMLElement): Promise<void> => {
      other.hidden = front !== other;
      own.hidden = front !== own;
      watched.filter((observer) => observer.targets.has(host)).forEach((observer) => observer.callback());
      await settle(fixture);
    };

    beforeEach(() => {
      watched = [];
      vi.stubGlobal(
        'ResizeObserver',
        class {
          private readonly entry: { callback: () => void; targets: Set<Element> };
          constructor(callback: () => void) {
            this.entry = { callback, targets: new Set<Element>() };
            watched.push(this.entry);
          }
          observe(target: Element): void {
            this.entry.targets.add(target);
          }
          unobserve(target: Element): void {
            this.entry.targets.delete(target);
          }
          disconnect(): void {
            this.entry.targets.clear();
          }
        },
      );
      onProfile = false;
      frame = mainArea();
      document.body.appendChild(frame);
      other = appWithMain();
      own = appWithMain();
      own.hidden = true;
      TestBed.configureTestingModule({
        providers: [
          {
            provide: TestComponentRenderer,
            useValue: {
              insertRootElement: (id: string): void => {
                const root = document.createElement('div');
                root.id = id;
                own.appendChild(root);
              },
              removeAllRootElements: (): void => undefined,
            },
          },
        ],
      });
      vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
        const isRow = this.classList.contains('kc-bar-row');
        const main = onProfile && this !== frame ? BELOW_THE_HOUSE_PAGE : FRAME_MAIN;
        const box = this.closest('[hidden]') !== null ? NOWHERE : isRow ? DEFAULT_ROW : this.tagName === 'MAIN' ? main : NOWHERE;
        const moved = isRow && box !== NOWHERE ? shift() : { x: 0, y: 0 };
        return new DOMRect(box.left + moved.x, box.top + moved.y, box.right - box.left, box.bottom - box.top);
      });
    });

    afterEach(() => {
      vi.restoreAllMocks();
      vi.unstubAllGlobals();
      frame.remove();
    });

    it('stands at its default place when it was drawn behind another app and comes to the front', async () => {
      await create();
      await bringToFront(own);

      expect(shift()).toEqual({ x: 0, y: 0 });
    });

    it('stays in the window on the profile and after it, where its own app has no height and the bar keeps its size', async () => {
      await create();
      await bringToFront(own);
      onProfile = true;
      globalThis.dispatchEvent(new Event('resize'));
      typeInto(input(), 'Asked on the profile');
      await settle(fixture);
      expect(shift()).toEqual({ x: 0, y: 0 });

      onProfile = false;
      await settle(fixture);

      expect(shift()).toEqual({ x: 0, y: 0 });
    });

    it('stands where the owner left it once it comes to the front, and still after another visit to the other app', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '30,-50');
      await create();
      await bringToFront(own);
      expect(shift()).toEqual({ x: 30, y: -50 });

      await bringToFront(other);
      await bringToFront(own);

      expect(shift()).toEqual({ x: 30, y: -50 });
      expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBe('30,-50');
    });

    it('stops watching its size when it goes away', async () => {
      await create();
      expect(watched.some((observer) => observer.targets.has(host))).toBe(true);

      fixture.destroy();

      expect(watched.some((observer) => observer.targets.has(host))).toBe(false);
    });
  });

  describe('inside a page that draws the bar for it', () => {
    let listener: (action: unknown) => void;
    let drawnBar: ReturnType<typeof vi.fn>;
    let bus: FakeBroadcast;
    const lastBar = () => drawnBar.mock.lastCall?.[0] as { content: { buttons?: readonly { key: string }[] } };
    const keys = (): string[] => (lastBar().content.buttons ?? []).map((button) => button.key);
    const choose = async (key: string): Promise<void> => {
      listener({ type: 'bar', command: { type: 'content', command: { kind: 'button', key } } });
      await flush();
    };

    beforeEach(() => {
      drawnBar = vi.fn();
      bus = new FakeBroadcast();
      const outside = {
        bar: drawnBar,
        onAction: (heard: (action: unknown) => void) => {
          listener = heard;
          return () => undefined;
        },
        report: vi.fn(),
        toast: vi.fn(),
        confirm: vi.fn(),
        ownAddress: 'http://127.0.0.1:5080',
        othersUnsaved: () => false,
      };
      TestBed.configureTestingModule({
        providers: [
          { provide: KC_FRAME_OUTSIDE, useValue: outside },
          { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        ],
      });
    });

    it('hands the bar over, also when it was folded away before', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, '1');
      await create();
      await flush();

      expect(roundButton()).toBeNull();
      expect(drawnBar).toHaveBeenCalled();
    });

    it('publishes its turn for the chat window of that page', async () => {
      await create();
      await flush();

      expect(bus.posted.map((message) => (message as { type: string }).type)).toContain('state');
    });

    it('shows the conversation outside the unseen bar', async () => {
      await create();
      turns.toggleOverlay();
      await flush();

      const transcript = host.querySelector('app-assistant-transcript');
      expect(transcript).not.toBeNull();
      expect(transcript!.closest('kc-bar')).toBeNull();

      transcript!.querySelector<HTMLButtonElement>('.kc-panel-close')!.click();
      await flush();
      expect(host.querySelector('app-assistant-transcript')).toBeNull();
    });

    it('leaves the conversation to the chat window while that is open, and stays closed when that closes', async () => {
      await create();
      const window = bus.open('auditus-assistant');
      const shown = () => host.querySelector('app-assistant-transcript') !== null;
      window.postMessage({ type: 'panel-shown' });
      turns.overlayOpen.set(true);
      await flush();
      expect(shown()).toBe(false);

      window.postMessage({ type: 'panel-closed' });
      await flush();
      expect(shown()).toBe(false);

      turns.overlayOpen.set(true);
      await flush();
      expect(shown()).toBe(true);
    });

    it('hands the undoing of a smoothed recording along and carries it out', async () => {
      await create();
      fixture.debugElement.injector
        .get(AssistantBarInput)
        .dictated({ text: 'Hello', beforeCleanup: 'Helo', origin: KcBarOrigin.DICTATED });
      await flush();
      expect(keys()).toContain('insert-original');

      await choose('insert-original');

      expect(input().value).toBe('Helo');
      expect(keys()).not.toContain('insert-original');
    });

    it('hands the silencing of the spoken answer along and carries it out', async () => {
      await create();
      speech.speaking.set(true);
      await flush();
      expect(keys()).toContain('speech-stop');

      await choose('speech-stop');

      expect(speech.stop).toHaveBeenCalled();
    });
  });
});
