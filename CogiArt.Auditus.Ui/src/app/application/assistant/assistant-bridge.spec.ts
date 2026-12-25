// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { createEnvironmentInjector, EnvironmentInjector, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantActionCard } from '../../domain/models/assistant/assistant-action-card.interface';
import { AssistantAnswerEvent } from '../../domain/models/assistant/assistant-answer-event.type';
import { AssistantStreamEvent } from '../../domain/models/assistant/assistant-stream-event.type';
import { SessionState } from '../../domain/models/session/session-state.type';
import { DataAssistantStreamService } from '../../infrastructure/api/data-assistant-stream.service';
import { AssistantBridgeChannel } from '../../infrastructure/broadcast/assistant-bridge.channel';
import { BROADCAST_PORT_FACTORY } from '../../infrastructure/broadcast/broadcast-port-factory.token';
import { FakeBroadcast } from '../../testing/fake-broadcast.testing';
import { SessionService } from '../session/session.service';
import { ShellWindowService } from '../shell/shell-window.service';
import { AssistantSpeechService } from './assistant-speech.service';
import { AssistantTurnMirrorService } from './assistant-turn-mirror.service';
import { AssistantTurnPublisherService } from './assistant-turn-publisher.service';
import { AssistantTurnService } from './assistant-turn.service';

const ACTIONS_URL = '/api/assistant/actions';
const LOCAL_ONLY = ['toggleOverlay', 'closeOverlay', 'holdsWork'];
const PRIVATE_OF_THE_OWNER = [
  'isEnd', 'apply', 'propose', 'showResult', 'openCard', 'cardOf', 'updateCard', 'settle', 'settleOpen', 'fail', 'markWithoutLookup',
  'appendAnswer', 'addMessage', 'addLine',
];

const CARD: AssistantActionCard = {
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

describe('the bridge between the bar and a mirror', () => {
  let bus: FakeBroadcast;
  let http: HttpTestingController;
  let bar: EnvironmentInjector;
  let turns: AssistantTurnService;
  let state: ReturnType<typeof signal<SessionState | null>>;
  let events: AssistantStreamEvent[];
  let speech: { prepare: ReturnType<typeof vi.fn>; failureKey: ReturnType<typeof signal<string | null>> };

  const flushEffects = (): void => TestBed.tick();

  const openBar = (hosted = true): void => {
    bar = createEnvironmentInjector(
      [
        AssistantBridgeChannel,
        AssistantTurnService,
        AssistantTurnPublisherService,
        { provide: ShellWindowService, useValue: { hosted, usesMirror: false } },
      ],
      TestBed.inject(EnvironmentInjector),
    );
    turns = bar.get(AssistantTurnService);
    bar.get(AssistantTurnPublisherService).start();
    flushEffects();
  };

  const openMirror = (): AssistantTurnMirrorService => {
    const window = createEnvironmentInjector([AssistantBridgeChannel, AssistantTurnMirrorService], TestBed.inject(EnvironmentInjector));
    const mirror = window.get(AssistantTurnMirrorService);
    flushEffects();
    return mirror;
  };

  beforeEach(() => {
    bus = new FakeBroadcast();
    events = [{ kind: 'content', text: 'Hi' }, { kind: 'action-proposed', card: CARD }, { kind: 'done' }];
    state = signal<SessionState | null>('SignedIn');
    speech = { prepare: vi.fn(), failureKey: signal<string | null>(null) };
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        { provide: SessionService, useValue: { state } },
        { provide: AssistantSpeechService, useValue: speech },
        {
          provide: DataAssistantStreamService,
          useValue: {
            open: async function* (): AsyncGenerator<AssistantStreamEvent> {
              yield* events;
            },
          },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  it('shows in the mirror what the bar holds after a full answer', async () => {
    openBar();
    const mirror = openMirror();
    const heard: AssistantAnswerEvent[] = [];
    mirror.answerEvents.subscribe((event) => heard.push(event));

    await turns.send('question');
    flushEffects();

    expect(mirror.messages()).toEqual(turns.messages());
    expect(mirror.messages().map((line) => line.content)).toEqual(['question', 'Hi', '']);
    expect(mirror.running()).toBe(false);
    expect(heard).toEqual([]);
  });

  it('lets a late mirror catch up', async () => {
    openBar();
    await turns.send('question');
    flushEffects();

    const mirror = openMirror();

    expect(mirror.messages()).toEqual(turns.messages());
  });

  it('brings stale mirrors in line when the bar starts anew', () => {
    const mirror = openMirror();
    mirror.messages.set([{ key: 'local-1', role: 'User', content: 'old', createdUtc: '2026-12-22T08:00:00.000Z' }]);

    openBar();

    expect(mirror.messages()).toEqual([]);
  });

  it('confirms a card from the mirror with exactly one server call, made by the bar', async () => {
    openBar();
    const mirror = openMirror();
    await turns.send('question');
    flushEffects();
    const card = mirror.messages()[2];

    mirror.confirmCard(card.key);

    const request = http.expectOne(ACTIONS_URL + '/p1/confirm');
    expect(request.request.method).toBe('POST');
    request.flush(null);
  });

  it.each([
    { command: 'confirm', key: 'local-3', pendingId: 'another' },
    { command: 'confirm', key: 'local-9', pendingId: 'p1' },
    { command: 'cancel', key: 'local-3', pendingId: 'another' },
    { command: 'undo', key: 'local-3', logId: 'p1' },
  ])('calls no server for $command of a card that is not the one named ($key)', async (command) => {
    openBar();
    await turns.send('question');
    flushEffects();

    bus.open('auditus-assistant').postMessage({ type: 'command', ...command });
  });

  it('does not confirm a card that was replaced meanwhile', async () => {
    openBar();
    await turns.send('question');
    events = [{ kind: 'action-proposed', card: { ...CARD, pendingId: 'p2' } }, { kind: 'done' }];
    await turns.send('again');
    flushEffects();

    bus.open('auditus-assistant').postMessage({ type: 'command', command: 'confirm', key: 'local-3', pendingId: 'p1' });
  });

  it('sends no command from a hidden window', async () => {
    openBar();
    const mirror = openMirror();
    await turns.send('question');
    flushEffects();
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');

    mirror.confirmCard(mirror.messages()[2].key);
  });

  it('asks for setup help through the bar, and refuses while the bar is hidden', async () => {
    const visibility = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
    openBar();
    const mirror = openMirror();
    const ask = vi.spyOn(turns, 'askSetupHelp').mockResolvedValue(true);

    expect(await mirror.askSetupHelp()).toBe(false);
    expect(ask).not.toHaveBeenCalled();

    visibility.mockReturnValue('visible');
    document.dispatchEvent(new Event('visibilitychange'));
    flushEffects();

    expect(await mirror.askSetupHelp()).toBe(true);
    expect(ask).toHaveBeenCalledOnce();
    expect(speech.prepare).toHaveBeenCalled();
  });

  it('empties the mirror at a sign-out', async () => {
    openBar();
    const mirror = openMirror();
    await turns.send('question');
    flushEffects();

    state.set('SignedOut');
    flushEffects();

    expect(mirror.messages()).toEqual([]);
  });

  it('opens no channel outside the client shell', async () => {
    openBar(false);
    await turns.send('question');
    flushEffects();

    expect(bus.opened).toEqual([]);
  });

  it('overrides in the mirror everything the turn service does beyond showing the overlay', () => {
    const methods = Object.getOwnPropertyNames(AssistantTurnService.prototype).filter(
      (name) => name !== 'constructor' && !LOCAL_ONLY.includes(name) && !PRIVATE_OF_THE_OWNER.includes(name),
    );
    const own = Object.getOwnPropertyNames(AssistantTurnMirrorService.prototype);

    expect(methods.filter((name) => !own.includes(name))).toEqual([]);
  });

  it('keeps a mirror from loading a new version while the bar works', () => {
    const mirror = openMirror();
    expect(mirror.holdsWork()).toBe(false);

    mirror.running.set(true);

    expect(mirror.holdsWork()).toBe(true);
  });

  it('never sends a question of its own', async () => {
    const mirror = openMirror();

    expect(await mirror.send()).toBe(false);
  });

  it('asks the bar for the help with the notification bot without sending any text', async () => {
    openBar();
    const send = vi.spyOn(turns, 'send').mockResolvedValue(true);
    const mirror = openMirror();

    await expect(mirror.askNotificationHelp()).resolves.toBe(true);

    expect(bus.posted).toContainEqual({ type: 'command', command: 'notification-help' });
    expect(speech.prepare).toHaveBeenCalledOnce();
    expect(send).toHaveBeenCalledExactlyOnceWith('notifications.assistant-question');
  });

  it('tells the mirror whether a bar is there to take a question', async () => {
    const lonely = openMirror();
    expect(lonely.barAvailable()).toBe(false);

    openBar();
    flushEffects();
    expect(lonely.barAvailable()).toBe(true);

    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
    document.dispatchEvent(new Event('visibilitychange'));
    flushEffects();
    expect(lonely.barAvailable()).toBe(false);
  });

  it('shows the mirror why the voice of the bar failed', () => {
    openBar();
    const mirror = openMirror();

    speech.failureKey.set('assistant.speech.busy');
    flushEffects();

    expect(mirror.speechFailureKey()).toBe('assistant.speech.busy');
  });
});
