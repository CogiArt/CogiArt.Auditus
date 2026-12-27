// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { By } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { TranslateLoader, TranslateService } from '@ngx-translate/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KC_SPEECH_SETTINGS_OPENER, kcTranslateLoader } from '@cogiart/common/core';
import { KcBarFieldDirective, KcBarOrigin } from '@cogiart/common/bar';
import { beforeInput, inputEvent } from '@cogiart/common/bar/testing/input-events.testing';
import { SpeechInputController } from '@cogiart/common/speech';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { MicrophoneAccessService } from '@cogiart/common/speech/media/microphone-access.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { WAIT } from '../../../application/polling/wait.token';
import { DataAssistantStreamService } from '../../../infrastructure/api/data-assistant-stream.service';
import { AssistantStreamEvent } from '../../../domain/models/assistant/assistant-stream-event.type';
import { settle, textOf } from '../../../testing/dom.testing';
import { fakeAudioCapture } from '../../../testing/fake-audio-capture.testing';
import { FakeSpeechApi, READY_SPEECH } from '../../../testing/fake-speech-api.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { speechTesting } from '../../../testing/speech.testing';
import { BAR_FRAME } from '../../../testing/bar-frame.testing';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantBarComponent } from './assistant-bar.component';
import { cascadedValue } from '../../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/testing/cascade.testing';

const HISTORY_URL = '/api/assistant/history';
const GUIDE_AT_START_URL = '/api/channel-setup/auto-open?atStart=true';
const WELCOME_URL = '/api/assistant/welcome';
const ROLE_NAME = 'Auditus';
const BAR_NAME = 'Ianus';

describe('AssistantBarComponent on the shared frame', () => {
  let fixture: ComponentFixture<AssistantBarComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let turns: AssistantTurnService;
  let mic: SpeechInputController;
  let api: FakeSpeechApi;
  let release: () => void;
  let open: ReturnType<typeof vi.fn>;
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

  const create = async (): Promise<void> => {
    const gate = new Promise<void>((resolve) => (release = resolve));
    open = vi.fn(async function* (): AsyncGenerator<AssistantStreamEvent> {
      yield { kind: 'start' };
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
        { provide: AudioCaptureService, useValue: fakeAudioCapture() },
        { provide: MicrophoneAccessService, useValue: { probe: vi.fn(async () => 'ok'), microphoneGranted: vi.fn(async () => true) } },
        { provide: KC_SPEECH_SETTINGS_OPENER, useValue: () => undefined },
        { provide: WAIT, useValue: new ManualWait().wait },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    turns = TestBed.inject(AssistantTurnService);
    TestBed.inject(Router).navigated = true;
    fixture = TestBed.createComponent(AssistantBarComponent);
    mic = fixture.debugElement.injector.get(SpeechInputController);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: HISTORY_URL }).flush([]);
    http.expectOne({ method: 'POST', url: GUIDE_AT_START_URL }).flush({ claimed: false, overview: null });
    http.expectOne({ method: 'POST', url: WELCOME_URL }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    const translate = TestBed.inject(TranslateService);
    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(translate.instant('bar.send')).not.toBe('bar.send');
    });
  };

  const input = (): HTMLInputElement => host.querySelector('#assistant-input') as HTMLInputElement;
  const field = (): KcBarFieldDirective => fixture.debugElement.query(By.directive(KcBarFieldDirective)).injector.get(KcBarFieldDirective);
  const flush = async (): Promise<void> => {
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();
  };
  const recognitionReady = async (): Promise<void> => {
    api.statusValue = READY_SPEECH;
    mic.refresh();
    await flush();
  };
  const dictate = async (text: string, correction: 'corrected' | 'uncorrected-timeout'): Promise<void> => {
    mic.toggle();
    await flush();
    mic.toggle();
    await flush();
    const request = api.transcriptions.at(-1);
    request?.answer.next({ text, correction });
    request?.answer.complete();
    await flush();
  };
  const type = async (text: string): Promise<void> => {
    input().dispatchEvent(beforeInput('insertText', text));
    input().value += text;
    input().dispatchEvent(inputEvent('insertText', text));
    await settle(fixture);
  };
  const press = async (key: string, target: Element = input(), init: KeyboardEventInit = {}): Promise<void> => {
    target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init }));
    await settle(fixture);
  };

  beforeEach(() => {
    globalThis.localStorage.clear();
    api = new FakeSpeechApi();
  });

  afterEach(() => {
    release?.();
    http.verify();
    globalThis.localStorage.clear();
  });

  it('draws the row as a labelled group with the listen stripe and the ear icon, named by the app and the shared bar', async () => {
    await create();

    const row = host.querySelector(BAR_FRAME.row) as HTMLElement;
    expect(row.getAttribute('role')).toBe('group');
    expect(row.classList.contains(BAR_FRAME.listenStripe)).toBe(true);
    expect(row.getAttribute('aria-label')).toBe(`${BAR_NAME}, role ${ROLE_NAME}`);
    const roleIcon = host.querySelector(BAR_FRAME.roleIcon) as HTMLElement;
    expect(roleIcon.getAttribute('title')).toBe(ROLE_NAME);
    expect(roleIcon.querySelector(`${BAR_FRAME.earIcon} svg`)).not.toBeNull();
    expect(roleIcon.querySelector(BAR_FRAME.earIcon)?.classList.contains(BAR_FRAME.listenIconClass)).toBe(true);
  });

  it('marks the field of the row as the frame field and keeps the field inside the frame row', async () => {
    await create();

    expect(fixture.debugElement.query(By.directive(KcBarFieldDirective)).nativeElement).toBe(input());
    expect(host.querySelector(BAR_FRAME.row)?.contains(input())).toBe(true);
  });

  it('sends on Enter through the frame, ignores an input method composition, and sends nothing for an empty field', async () => {
    await create();
    await press('Enter');
    expect(open).not.toHaveBeenCalled();

    await type('Hello');
    await press('Enter', input(), { isComposing: true });
    expect(open).not.toHaveBeenCalled();

    await press('Enter');
    expect(open).toHaveBeenCalledWith('Hello', expect.any(AbortSignal), expect.anything());
    expect(input().value).toBe('');
  });

  it('grows with its text like the bars of the other apps: one row to start with, then as high as the text', async () => {
    await create();
    const field = input() as unknown as HTMLTextAreaElement;
    expect(field.tagName).toBe('TEXTAREA');
    expect(field.rows).toBe(1);
    expect(host.querySelector('.kc-bar-row')!.classList).toContain('kc-bar-row-multiline');

    Object.defineProperty(field, 'scrollHeight', { configurable: true, get: () => 63 });
    await type('Hello\nworld');

    expect(field.style.height).not.toBe('');
  });

  it('writes in the field as the one-line field did, and keeps a long hint on one line so that an empty bar stays low', async () => {
    await create();
    const sheets = Array.from(document.styleSheets) as CSSStyleSheet[];
    const declared = (property: string): string => sheets.map((sheet) => cascadedValue(input(), sheet, property)).filter((value) => value !== '').at(-1) ?? '';

    expect(declared('font-size')).toBe('var(--fontSizeBase)');
    expect(declared('font-weight')).toBe('500');
    expect(declared('line-height')).toBe('1.5');
    expect(sheets.flatMap((sheet) => Array.from(sheet.cssRules).map((rule) => rule.cssText)).some((rule) => /\.bar-input[^{]*::placeholder[^{]*\{[^}]*white-space: nowrap/.test(rule))).toBe(true);
  });

  it('does not send on Shift+Enter and leaves the key to the field, which makes a new line of it', async () => {
    await create();
    await type('Hello');
    const event = new KeyboardEvent('keydown', { key: 'Enter', shiftKey: true, bubbles: true, cancelable: true });

    input().dispatchEvent(event);
    await settle(fixture);

    expect(open).not.toHaveBeenCalled();
    expect(event.defaultPrevented).toBe(false);
    expect(input().value).toBe('Hello');
  });

  it('puts a recognised text behind what was typed and announces it as dictated, whether the model corrected it or not', async () => {
    await create();
    await type('Note:');

    mic.transcripts.next({ text: 'zeig die Notizen', beforeCleanup: null, correction: 'uncorrected-timeout' });
    await settle(fixture);
    mic.transcripts.next({ text: 'Show the notes.', beforeCleanup: null, correction: 'corrected' });
    await settle(fixture);

    expect(input().value).toBe('Note: zeig die Notizen Show the notes.');
    const runs = field().runs();
    expect(runs.map((run) => run.origin)).toEqual([KcBarOrigin.TYPED, KcBarOrigin.DICTATED]);
    expect(runs.map((run) => run.text).join('')).toBe(input().value);
  });

  it('inserts the text before the smoothing as dictated text too, so no foreign run appears', async () => {
    await create();
    await type('Note:');
    mic.transcripts.next({ text: 'Show the notes.', beforeCleanup: 'Um, show the notes.', correction: 'corrected' });
    await settle(fixture);

    (host.querySelector('#assistant-insert-original') as HTMLButtonElement).click();
    await settle(fixture);

    expect(input().value).toBe('Note: Um, show the notes.');
    expect(field().runs().map((run) => run.origin)).toEqual([KcBarOrigin.TYPED, KcBarOrigin.DICTATED]);
    expect(field().runs().map((run) => run.text).join('')).toBe(input().value);
  });

  it('draws the microphone and the mark for an uncorrected text itself, and drops the mark when the text was sent', async () => {
    await create();
    await recognitionReady();
    const microphone = host.querySelector(BAR_FRAME.microphone) as HTMLButtonElement;
    expect(microphone.getAttribute('aria-label')).toBe('Talk mode off');
    expect(host.querySelector(BAR_FRAME.uncorrectedMark)).toBeNull();

    await dictate('zeig die Notizen', 'uncorrected-timeout');
    expect(textOf(host.querySelector(BAR_FRAME.uncorrectedMark))).toBe('Not corrected');

    (host.querySelector(BAR_FRAME.send) as HTMLButtonElement).click();
    await settle(fixture);
    expect(mic.uncorrected()).toBe(false);
    expect(host.querySelector(BAR_FRAME.uncorrectedMark)).toBeNull();
  });

  it('shows the hint of the microphone once, above the row so the field keeps its width, and leaves the frame without a second message of its own', async () => {
    await create();
    await recognitionReady();

    await dictate('   ', 'corrected');

    expect(textOf(host.querySelector('#assistant-microphone-hint'))).toBe('Nothing was recognised. Speak again or type the question.');
    expect(host.querySelector(BAR_FRAME.row)?.contains(host.querySelector('#assistant-microphone-hint'))).toBe(false);
    expect(host.querySelector(BAR_FRAME.speechMessage)).toBeNull();
  });

  it('closes the overlay on Esc inside the bar and leaves it alone when Esc comes from elsewhere on the page', async () => {
    await create();
    turns.overlayOpen.set(true);
    await settle(fixture);
    const elsewhere = document.createElement('button');
    document.body.appendChild(elsewhere);

    await press('Escape', elsewhere);
    expect(turns.overlayOpen()).toBe(true);

    await press('Escape');
    expect(turns.overlayOpen()).toBe(false);
    elsewhere.remove();
  });

  it('puts the focus back into the field after the send icon was used', async () => {
    await create();
    await type('Hello');

    (host.querySelector(BAR_FRAME.send) as HTMLButtonElement).click();
    await settle(fixture);

    expect(document.activeElement).toBe(input());
    expect(open).toHaveBeenCalledTimes(1);
  });

  it('turns the send icon into the stop icon while a turn runs and ends the turn with it', async () => {
    await create();
    await type('Hello');
    await press('Enter');
    expect(turns.running()).toBe(true);
    expect(host.querySelector(BAR_FRAME.send)).toBeNull();

    (host.querySelector(BAR_FRAME.stop) as HTMLButtonElement).click();
    await settle(fixture);

    expect(turns.running()).toBe(false);
  });
});
