// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { TranslateService } from '@ngx-translate/core';
import libraryBarTexts from '../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/bar/i18n/en.json';
import { BROADCAST_PORT_FACTORY } from '../../infrastructure/broadcast/broadcast-port-factory.token';
import { ShellWindowService } from '../../application/shell/shell-window.service';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { AssistantTurnService } from '../../application/assistant/assistant-turn.service';
import { settle } from '../../testing/dom.testing';
import { FakeBroadcast } from '../../testing/fake-broadcast.testing';
import { speechTesting } from '../../testing/speech.testing';
import { englishTranslation, useEnglish } from '../../testing/translation.testing';
import { PanelComponent } from './panel.component';

const HISTORY_URL = '/api/assistant/history';

describe('PanelComponent', () => {
  let fixture: ComponentFixture<PanelComponent>;
  let http: HttpTestingController;
  let bus: FakeBroadcast;
  let closePanel: ReturnType<typeof vi.fn>;
  let host: HTMLElement;

  beforeEach(async () => {
    bus = new FakeBroadcast();
    closePanel = vi.fn();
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
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PanelComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne(HISTORY_URL).flush([]);
    await settle(fixture);
  });

  afterEach(() => http.verify());

  it('shows the conversation without an input and asks for no greeting and no setup guide', () => {
    expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
    expect(host.querySelector('input, textarea')).toBeNull();
  });

  it('marks the page transparent', () => {
    expect(document.documentElement.classList).toContain('auditus-panel-page');
  });

  it('hides itself through the shell, tells the bar and keeps the conversation for the next showing', async () => {
    host.querySelector<HTMLButtonElement>('#assistant-close')!.click();
    await settle(fixture);

    expect(closePanel).toHaveBeenCalledOnce();
    expect(bus.posted).toContainEqual({ type: 'panel-closed' });
    expect(TestBed.inject(AssistantTurnService).overlayOpen()).toBe(true);
  });

  it('hides when the bar asks for it', async () => {
    bus.open('auditus-assistant').postMessage({ type: 'close-panel' });
    await settle(fixture);

    expect(closePanel).toHaveBeenCalledOnce();
  });

  it('hides on Escape', async () => {
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));
    await settle(fixture);

    expect(closePanel).toHaveBeenCalledOnce();
  });
});

describe('PanelComponent in the chat window of a page of several apps', () => {
  it('closes that window instead of hiding the conversation', async () => {
    const close = vi.fn();
    TestBed.configureTestingModule({
      imports: [PanelComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        ...speechTesting(),
        { provide: BROADCAST_PORT_FACTORY, useValue: new FakeBroadcast().open },
        { provide: KC_FRAME_OUTSIDE, useValue: { chat: { close, open: vi.fn() } } },
      ],
    });
    useEnglish();
    // In the app the library's texts are merged under Auditus' own (kcTranslateLoader).
    TestBed.inject(TranslateService).setTranslation('en', libraryBarTexts, true);
    const fixture = TestBed.createComponent(PanelComponent);
    fixture.detectChanges();
    await settle(fixture);

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('#assistant-close')!.click();
    await settle(fixture);

    expect(close).toHaveBeenCalledOnce();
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
  const button = (host: HTMLElement) => host.querySelector<HTMLButtonElement>('#assistant-all-conversations');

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
