// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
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
    const fixture = TestBed.createComponent(PanelComponent);
    fixture.detectChanges();
    await settle(fixture);

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('#assistant-close')!.click();
    await settle(fixture);

    expect(close).toHaveBeenCalledOnce();
  });
});
