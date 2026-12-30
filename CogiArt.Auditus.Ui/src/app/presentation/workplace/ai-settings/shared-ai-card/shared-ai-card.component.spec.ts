// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SharedAiStatus } from '../../../../domain/models/llm/shared-ai-status.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { SharedAiCardComponent } from './shared-ai-card.component';

const STATUS_URL = '/api/llm/shared';
const OFFER_URL = '/api/llm/shared/offer';
const CHOICE_URL = '/api/llm/shared/choice';
const ADDRESS = 'https://provider.example.test/v1';
const MODEL = { modelId: 'm1', modelName: 'Invented Model', apiModelId: 'invented-1' };
const OFFER = {
  outcome: 'Content',
  providers: [{ providerId: 'p1', providerName: 'Invented Provider', address: ADDRESS, usable: true, models: [MODEL] }],
  onlyAtSource: ['Local Box'],
};
const CHOICE = { providerId: 'p1', providerName: 'Invented Provider', address: ADDRESS, ...MODEL, pause: 'None' as const };

const statusOf = (part: Partial<SharedAiStatus> = {}): SharedAiStatus => ({
  paired: true,
  locked: false,
  connectedApps: false,
  choice: null,
  voiceAtHouse: false,
  ...part,
});

describe('SharedAiCardComponent', () => {
  let fixture: ComponentFixture<SharedAiCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (status: SharedAiStatus, framed = false): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SharedAiCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        ...(framed ? [{ provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'https://auditus.example.org' } }] : []),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SharedAiCardComponent);
    host = fixture.nativeElement as HTMLElement;
    document.body.appendChild(host);
    await settle(fixture);
    http.expectOne(STATUS_URL).flush(status);
    await settle(fixture);
  };

  const press = async (id: string): Promise<void> => {
    host.querySelector<HTMLButtonElement>(id)?.click();
    await settle(fixture);
  };

  const look = async (answer: object = OFFER): Promise<void> => {
    await press('#shared-ai-view');
    http.expectOne({ method: 'POST', url: OFFER_URL }).flush(answer);
    await settle(fixture);
  };

  const dialog = (): HTMLElement | null => document.querySelector('ngb-modal-window');

  const confirmDialog = async (): Promise<void> => {
    const buttons = Array.from(dialog()?.querySelectorAll<HTMLButtonElement>('button') ?? []);
    buttons[buttons.length - 1].click();
    await settle(fixture);
  };

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    host.remove();
    try {
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('says that the own providers are used and asks nothing by itself', async () => {
    await create(statusOf());

    expect(textOf(host.querySelector('#shared-ai-current'))).toContain('Own providers');
    expect(host.querySelector('#shared-ai-own')).toBeNull();
  });

  it('offers no look without a common sign-in', async () => {
    await create(statusOf({ paired: false }));

    expect(host.querySelector('#shared-ai-view')).toBeNull();
    expect(textOf(host)).toContain('common sign-in');
  });

  it('shows the offer after a look, with what stays there', async () => {
    await create(statusOf());

    await look();

    expect(textOf(host.querySelector('#shared-ai-model'))).toContain('Invented Model');
    expect(textOf(host)).toContain('Local Box');
  });

  it('says why nothing is offered', async () => {
    await create(statusOf());

    await look({ outcome: 'Unreachable', providers: [], onlyAtSource: [] });

    expect(textOf(host)).toContain('cannot be reached');
    expect(host.querySelector('#shared-ai-use')).toBeNull();
  });

  it('takes a model over only after a confirmation that names provider, address, model and what goes there', async () => {
    await create(statusOf());
    await look();

    await press('#shared-ai-use');

    const text = textOf(dialog());
    for (const part of ['Invented Provider', ADDRESS, 'Invented Model (invented-1)', 'mail', 'dictated texts']) expect(text).toContain(part);
    http.expectNone(CHOICE_URL);
    await confirmDialog();
    const request = http.expectOne({ method: 'PUT', url: CHOICE_URL });
    expect(request.request.body).toEqual({ providerId: 'p1', address: ADDRESS, modelId: 'm1', apiModelId: 'invented-1' });
    request.flush(null);
    http.expectOne(STATUS_URL).flush(statusOf({ choice: CHOICE }));
    await settle(fixture);
    expect(textOf(host.querySelector('#shared-ai-current'))).toContain('Invented Model');
  });

  it('says that the offer changed when the server no longer finds what was confirmed', async () => {
    await create(statusOf());
    await look();
    await press('#shared-ai-use');
    await confirmDialog();

    http.expectOne(CHOICE_URL).flush(null, { status: 409, statusText: 'Conflict' });
    http.expectOne(STATUS_URL).flush(statusOf());
    await settle(fixture);

    expect(textOf(host.querySelector('[role="alert"]'))).toContain('Look again');
  });

  it('takes nothing over while the IT locks the providers', async () => {
    await create(statusOf({ locked: true }));

    await look();

    expect(host.querySelector<HTMLButtonElement>('#shared-ai-use')?.disabled).toBe(true);
  });

  it.each([
    ['Revoked', 'ended the connection'],
    ['Changed', 'address or the model'],
    ['ProviderGone', 'no longer offered'],
    ['NotPaired', 'no longer connected'],
    ['NotGranted', 'no longer allowed'],
    ['Locked', 'IT'],
    ['Unconfirmed', '48 hours'],
  ] as const)('shows the pause %s with its reason and the next step', async (pause, reason) => {
    await create(statusOf({ choice: { ...CHOICE, pause } }));

    const text = textOf(host.querySelector('#shared-ai-pause'));
    expect(text).toContain(reason);
    expect(text.toLowerCase()).toContain('no model answers');
  });

  it('does not ask for a new choice while a pause lifts by itself', async () => {
    await create(statusOf({ choice: { ...CHOICE, pause: 'Unconfirmed' } }));

    const text = textOf(host.querySelector('#shared-ai-pause'));
    expect(text).toContain('lifts by itself');
    expect(text).not.toContain('choose again');
  });

  it('offers only the way back while the provider settings are locked', async () => {
    await create(statusOf({ locked: true, choice: { ...CHOICE, pause: 'Locked' } }));

    const text = textOf(host.querySelector('#shared-ai-pause'));
    expect(text).toContain('only thing possible');
    expect(textOf(host)).not.toContain('Switching is not possible');
    expect(text).not.toContain('choose again');
  });

  it('says that it loads while it looks at the offer', async () => {
    await create(statusOf());
    const line = (): string => textOf(host.querySelector('#shared-ai-status'));

    await press('#shared-ai-view');
    expect(line()).toContain('Loading');

    http.expectOne({ method: 'POST', url: OFFER_URL }).flush(OFFER);
    await settle(fixture);
    expect(line()).toBe('');
  });

  it('goes back to the own providers after a confirmation', async () => {
    await create(statusOf({ choice: CHOICE }));

    await press('#shared-ai-own');
    http.expectNone(CHOICE_URL);
    await confirmDialog();
    http.expectOne({ method: 'DELETE', url: CHOICE_URL }).flush(null);
    http.expectOne(STATUS_URL).flush(statusOf());
    await settle(fixture);

    expect(textOf(host.querySelector('#shared-ai-current'))).toContain('Own providers');
  });

  it('says that connected apps keep getting the own providers only when an app is connected', async () => {
    await create(statusOf({ connectedApps: true }));

    expect(host.querySelector('#shared-ai-connected')).not.toBeNull();
  });

  it('says nothing about connected apps without one', async () => {
    await create(statusOf());

    expect(host.querySelector('#shared-ai-connected')).toBeNull();
  });

  it('inside a page of several apps says as well that the own providers rest, also while paused', async () => {
    await create(statusOf({ choice: { ...CHOICE, pause: 'Revoked' } }), true);

    expect(textOf(host.querySelector('#shared-ai-resting'))).toBe("Auditus' own providers are resting.");
  });

  it('inside a page of several apps looks, but sends the switch to the own page', async () => {
    const open = vi.spyOn(window, 'open').mockReturnValue(null);
    await create(statusOf({ choice: CHOICE }), true);

    await look();
    await press('#shared-ai-use');
    await press('#shared-ai-own');

    expect(open).toHaveBeenCalledTimes(2);
    expect(String(open.mock.calls[0][0])).toContain('/settings#ai');
    expect(dialog()).toBeNull();
    http.expectNone(CHOICE_URL);
    open.mockRestore();
  });
});
