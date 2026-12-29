// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcShellAppearanceService } from '@cogiart/common/appearance/kc-shell-appearance.service';
import { KC_FRAME_OUTSIDE, KcFrameAction, KcFrameChat } from '@cogiart/common/frame';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { TranslateService } from '@ngx-translate/core';
import libraryBarTexts from '../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/bar/i18n/en.json';
import { BROADCAST_PORT_FACTORY } from '../../infrastructure/broadcast/broadcast-port-factory.token';
import { ShellWindowService } from '../../application/shell/shell-window.service';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { AssistantTurnMirrorService } from '../../application/assistant/assistant-turn-mirror.service';
import { assistantTurnServiceFactory } from '../../application/assistant/assistant-turn-service.factory';
import { AssistantTurnService } from '../../application/assistant/assistant-turn.service';
import { settle } from '../../testing/dom.testing';
import { FakeBroadcast } from '../../testing/fake-broadcast.testing';
import { speechTesting } from '../../testing/speech.testing';
import { englishTranslation, useEnglish } from '../../testing/translation.testing';
import { PanelComponent } from './panel.component';

const HISTORY_URL = '/api/assistant/history';
const LINE_UTC = '2026-12-09T08:30:00Z';

const closeButton = (host: HTMLElement): HTMLButtonElement => host.querySelector<HTMLButtonElement>('.kc-panel-close')!;

const escape = (target: EventTarget, init: KeyboardEventInit = {}): void => {
  target.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true, ...init }));
};

describe('PanelComponent', () => {
  let fixture: ComponentFixture<PanelComponent>;
  let http: HttpTestingController;
  let bus: FakeBroadcast;
  let closePanel: ReturnType<typeof vi.fn>;
  let listenOnly: ReturnType<typeof vi.fn>;
  let host: HTMLElement;

  beforeEach(async () => {
    bus = new FakeBroadcast();
    closePanel = vi.fn();
    listenOnly = vi.fn();
    TestBed.configureTestingModule({
      imports: [PanelComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        ...speechTesting(),
        { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        { provide: ShellWindowService, useValue: { hosted: true, usesMirror: false } },
        { provide: ShellSignalService, useValue: { closePanel } },
        { provide: KcShellAppearanceService, useValue: { listenOnly } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PanelComponent);
    host = fixture.nativeElement as HTMLElement;
    document.body.append(host);
    fixture.detectChanges();
    http.expectOne(HISTORY_URL).flush([]);
    await settle(fixture);
  });

  afterEach(() => http.verify());

  it('shows the conversation without an input and asks for no greeting and no setup guide', () => {
    expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
    expect(host.querySelector('input, textarea')).toBeNull();
  });

  it('fills the window with the shared card and its head: symbol, name of the app, delete and close', () => {
    const frame = host.querySelector('kc-panel-frame')!;

    expect([...frame.classList]).toEqual(expect.arrayContaining(['card-outline', 'kc-panel-fill']));
    expect(frame.getAttribute('aria-label')).toBe('Auditus');
    expect(frame.querySelector('.kc-panel-role-icon kc-icon-ear')).not.toBeNull();
    expect(Array.from(frame.querySelectorAll('.kc-panel-head button')).map((button) => button.className.match(/kc-panel-\w+/)?.[0])).toEqual(['kc-panel-new', 'kc-panel-close']);
  });

  it('listens to theme and language of the client and never sends its own', () => {
    expect(listenOnly).toHaveBeenCalledOnce();
  });

  it('marks the page transparent', () => {
    expect(document.documentElement.classList).toContain('auditus-panel-page');
  });

  it('hides itself through the shell, tells the bar and keeps the conversation for the next showing', async () => {
    TestBed.inject(AssistantTurnService).messages.set([{ key: '1', role: 'User', createdUtc: LINE_UTC, content: 'Hi' }]);
    closeButton(host).click();
    await settle(fixture);

    expect(closePanel).toHaveBeenCalledOnce();
    expect(bus.posted).toContainEqual({ type: 'panel-closed' });
    expect(host.querySelectorAll('#assistant-log .line')).toHaveLength(1);

    closeButton(host).click();
    await settle(fixture);
    expect(closePanel).toHaveBeenCalledTimes(2);
  });

  it('hides when the bar asks for it', async () => {
    bus.open('auditus-assistant').postMessage({ type: 'close-panel' });
    await settle(fixture);

    expect(closePanel).toHaveBeenCalledOnce();
  });

  it('hides on Escape', async () => {
    escape(document);
    await settle(fixture);

    expect(closePanel).toHaveBeenCalledOnce();
  });

  it('hides once on Escape inside the conversation', async () => {
    escape(host.querySelector('#assistant-log')!);
    await settle(fixture);

    expect(closePanel).toHaveBeenCalledOnce();
  });

  it('leaves Escape alone when it is held, was used by something else or belongs to an open dialog', async () => {
    escape(document, { repeat: true });
    const used = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
    used.preventDefault();
    document.dispatchEvent(used);
    vi.spyOn(TestBed.inject(NgbModal), 'hasOpenModals').mockReturnValue(true);
    escape(document);
    await settle(fixture);

    expect(closePanel).not.toHaveBeenCalled();
  });
});

describe('PanelComponent in the chat window of a page of several apps', () => {
  let fixture: ComponentFixture<PanelComponent>;
  let host: HTMLElement;
  let page: HTMLElement;
  let act: (action: KcFrameAction) => void;
  let listenOnly: ReturnType<typeof vi.fn>;
  let bus: FakeBroadcast;

  const open = async (chat: KcFrameChat): Promise<void> => {
    listenOnly = vi.fn();
    act = () => undefined;
    bus = new FakeBroadcast();
    const onAction = (handler: (action: KcFrameAction) => void) => {
      act = handler;
      return () => undefined;
    };
    TestBed.configureTestingModule({
      imports: [PanelComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        ...speechTesting(),
        { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        { provide: KC_FRAME_OUTSIDE, useValue: { chat, onAction } },
        { provide: KcShellAppearanceService, useValue: { listenOnly } },
      ],
    });
    useEnglish();
    // In the app the library's texts are merged under Auditus' own (kcTranslateLoader).
    TestBed.inject(TranslateService).setTranslation('en', libraryBarTexts, true);
    fixture = TestBed.createComponent(PanelComponent);
    host = fixture.nativeElement as HTMLElement;
    page = document.createElement('div');
    page.append(host);
    document.body.append(page);
    await settle(fixture);
  };

  afterEach(() => page.remove());

  it('closes that window with the cross, also after it was closed and shown again', async () => {
    const close = vi.fn();
    await open({ close, open: vi.fn() });

    closeButton(host).click();
    await settle(fixture);
    expect(close).toHaveBeenCalledTimes(1);

    closeButton(host).click();
    await settle(fixture);
    expect(close).toHaveBeenCalledTimes(2);
  });

  it('tells the bar that it is there, also a bar that starts later, and that it goes', async () => {
    const said = (type: string): number => bus.posted.filter((message) => (message as { type: string }).type === type).length;
    await open({ close: vi.fn(), open: vi.fn() });
    expect(said('panel-shown')).toBe(1);

    const state = { running: false, currentSkill: null, errorCode: null, clearing: false, actionBusy: false, barVisible: true, speechFailureKey: null };
    bus.open('auditus-assistant').postMessage({ type: 'state', state });
    expect(said('panel-shown')).toBe(2);

    closeButton(host).click();
    expect(said('panel-closed')).toBe(1);
    window.dispatchEvent(new Event('pagehide'));
    expect(said('panel-closed')).toBe(2);
    fixture.destroy();
    expect(said('panel-closed')).toBe(3);
  });

  it('closes that window with Escape, once each time it is shown, wherever the focus is', async () => {
    const close = vi.fn();
    await open({ close, open: vi.fn() });

    escape(document.body);
    await settle(fixture);
    expect(close).toHaveBeenCalledTimes(1);

    escape(host.querySelector('#assistant-log')!);
    await settle(fixture);
    expect(close).toHaveBeenCalledTimes(2);
  });

  it('leaves Escape to the list of all conversations that stands in its place', async () => {
    const close = vi.fn();
    await open({ close, open: vi.fn(), showAll: vi.fn() });
    page.hidden = true;

    escape(document.body);
    await settle(fixture);
    expect(close).not.toHaveBeenCalled();

    page.hidden = false;
    escape(document.body);
    await settle(fixture);
    expect(close).toHaveBeenCalledOnce();
  });

  describe('that draws the card and the head itself', () => {
    let close: ReturnType<typeof vi.fn<() => void>>;
    let panel: ReturnType<typeof vi.fn<NonNullable<KcFrameChat['panel']>>>;

    beforeEach(async () => {
      close = vi.fn<() => void>();
      panel = vi.fn<NonNullable<KcFrameChat['panel']>>();
      await open({ close, open: vi.fn(), panel });
    });

    it('draws neither, keeps the conversation and still listens to the client', () => {
      expect(host.querySelector('header, .card-outline, .kc-panel-fill')).toBeNull();
      expect(host.querySelector('#assistant-log')).not.toBeNull();
      expect(listenOnly).toHaveBeenCalledOnce();
    });

    it('reports the delete command with its own word, usable only while there is something to delete', async () => {
      expect(panel).toHaveBeenLastCalledWith({ showNew: true, newDisabled: true, newLabel: 'Delete conversation', actions: [] });

      TestBed.inject(AssistantTurnService).messages.set([{ key: '1', role: 'User', createdUtc: LINE_UTC, content: 'Hi' }]);
      await settle(fixture);
      expect(panel).toHaveBeenLastCalledWith(expect.objectContaining({ newDisabled: false }));

      fixture.destroy();
      expect(panel).toHaveBeenLastCalledWith(null);
    });

    it('asks before it deletes, and closes, when the head around asks for it', async () => {
      const configure = vi.fn();
      const dialog = { componentInstance: { configure }, result: new Promise(() => undefined), dismiss: vi.fn() } as unknown as NgbModalRef;
      const modalOpen = vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue(dialog);
      const clearHistory = vi.spyOn(TestBed.inject(AssistantTurnService), 'clearHistory');

      act({ type: 'panel', command: 'new' });
      expect(modalOpen).not.toHaveBeenCalled();

      TestBed.inject(AssistantTurnService).messages.set([{ key: '1', role: 'User', createdUtc: LINE_UTC, content: 'Hi' }]);
      await settle(fixture);
      act({ type: 'panel', command: 'new' });
      TestBed.inject(HttpTestingController).expectOne('/api/assistant/history/retention').flush({ days: 92 });
      expect(modalOpen).toHaveBeenCalledOnce();
      expect(clearHistory).not.toHaveBeenCalled();

      act({ type: 'panel', command: 'close' });
      act({ type: 'panel', command: 'close' });
      expect(close).toHaveBeenCalledTimes(2);
    });
  });
});

describe('PanelComponent in a mirror of the input bar', () => {
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('names the days in the delete confirmation and hands the deletion to the bar', async () => {
    const bus = new FakeBroadcast();
    TestBed.configureTestingModule({
      imports: [PanelComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        ...speechTesting(),
        { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        { provide: ShellWindowService, useValue: { hosted: true, usesMirror: true } },
        { provide: ShellSignalService, useValue: { closePanel: vi.fn() } },
        { provide: KcShellAppearanceService, useValue: { listenOnly: vi.fn() } },
        { provide: AssistantTurnService, useFactory: assistantTurnServiceFactory },
      ],
    });
    useEnglish();
    const configure = vi.fn();
    const dialog = { componentInstance: { configure }, result: Promise.resolve(true), dismiss: vi.fn() } as unknown as NgbModalRef;
    vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue(dialog);
    const fixture = TestBed.createComponent(PanelComponent);
    fixture.detectChanges();
    const turns = TestBed.inject(AssistantTurnService);
    expect(turns).toBeInstanceOf(AssistantTurnMirrorService);
    turns.messages.set([{ key: '1', role: 'User', createdUtc: LINE_UTC, content: 'Hi' }]);
    await settle(fixture);

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.kc-panel-new')!.click();
    TestBed.inject(HttpTestingController).expectOne({ method: 'GET', url: `${HISTORY_URL}/retention` }).flush({ days: 30 });
    await settle(fixture);

    expect(configure.mock.calls[0][0].message).toContain('kept for 30 days');
    expect(bus.posted).toContainEqual({ type: 'command', command: 'clear' });
  });
});

describe('PanelComponent: all conversations', () => {
  const open = async (chat?: object): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      imports: [PanelComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        ...speechTesting(),
        { provide: BROADCAST_PORT_FACTORY, useValue: new FakeBroadcast().open },
        { provide: ShellWindowService, useValue: { hosted: true, usesMirror: false } },
        { provide: ShellSignalService, useValue: { closePanel: vi.fn() } },
        ...(chat === undefined ? [] : [{ provide: KC_FRAME_OUTSIDE, useValue: { chat } }]),
      ],
    });
    useEnglish();
    // In the app the library's texts are merged under Auditus' own (kcTranslateLoader).
    TestBed.inject(TranslateService).setTranslation('en', libraryBarTexts, true);
    const fixture = TestBed.createComponent(PanelComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne(HISTORY_URL).flush([]);
    await settle(fixture);
    return fixture.nativeElement as HTMLElement;
  };
  const button = (host: HTMLElement) => host.querySelector<HTMLButtonElement>('.kc-panel-all');

  it('offers nothing of the kind on its own page', async () => {
    expect(button(await open())).toBeNull();
  });

  it('offers nothing where the window around cannot list the conversations', async () => {
    expect(button(await open({ close: vi.fn(), open: vi.fn() }))).toBeNull();
  });

  it('asks the window around for the list when the command is used', async () => {
    const showAll = vi.fn();
    const host = await open({ showAll, close: vi.fn(), open: vi.fn() });

    expect(button(host)!.getAttribute('aria-label')).toBe('All conversations');
    expect(showAll).not.toHaveBeenCalled();
    button(host)!.click();

    expect(showAll).toHaveBeenCalledOnce();
  });
});
