// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { KC_SPEECH_SETTINGS_OPENER } from '@cogiart/common/core';
import { SpeechInputController } from '@cogiart/common/speech/input/speech-input.controller';
import { AssistantSpeechService } from '../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../application/assistant/assistant-turn.service';
import { SessionExpiryService } from '../../application/session/session-expiry.service';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { ShellWindowService } from '../../application/shell/shell-window.service';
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
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

describe('BarComponent', () => {
  let fixture: ComponentFixture<BarComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let bus: FakeBroadcast;
  let signals: Record<string, ReturnType<typeof vi.fn>>;
  let speech: Record<string, unknown>;

  const session = (state: string) => ({ state, passwordMinLength: 12, passwordMaxLength: 128 });

  const create = async (state = 'SignedIn'): Promise<void> => {
    bus = new FakeBroadcast();
    signals = Object.fromEntries(
      ['ready', 'sent', 'close', 'escape', 'login', 'toggleConversation', 'openSettings', 'drag', 'closePanel'].map((name) => [name, vi.fn()]),
    );
    speech = { refresh: vi.fn(), prepare: vi.fn(), stop: vi.fn(), speaking: signal(false) };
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
        { provide: AssistantSpeechService, useValue: speech },
        {
          provide: DataAssistantStreamService,
          useValue: {
            open: async function* (): AsyncGenerator<AssistantStreamEvent> {
              yield { kind: 'content', text: 'Answer' };
              yield { kind: 'done' };
            },
          },
        },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(BarComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne(SESSION_URL).flush(session(state));
    await settle(fixture);
    if (state === 'SignedIn') http.expectOne(HISTORY_URL).flush([]);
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

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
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
});
