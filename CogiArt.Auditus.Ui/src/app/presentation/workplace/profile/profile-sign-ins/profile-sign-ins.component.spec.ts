// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SessionService } from '../../../../application/session/session.service';
import { OwnerNotificationOverviewService } from '../../../../application/owner-notifications/owner-notification-overview.service';
import { OwnerNotificationOverview } from '../../../../domain/models/owner-notifications/owner-notification-overview.interface';
import { SignInEvent } from '../../../../domain/models/session/sign-in-event.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { ownerNotificationOverviewOf } from '../../../../testing/owner-notifications.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import de from '../../../../../assets/i18n/de.json';
import en from '../../../../../assets/i18n/en.json';
import fr from '../../../../../assets/i18n/fr.json';
import itTexts from '../../../../../assets/i18n/it.json';
import { SignInEventList } from '../../../../domain/models/session/sign-in-event-list.interface';
import { ProfileSignInsComponent } from './profile-sign-ins.component';

const EVENTS_URL = '/api/session/events';
const PAGE_SIZE = 10;
const SIGN_IN: SignInEvent = {
  occurredUtc: '2026-12-05T08:00:00Z',
  kind: 'SignIn',
  outcome: 'Succeeded',
  method: 'Password',
  ip: '203.0.113.7',
  platform: 'Windows',
  browser: 'Edge',
  currentSession: true,
};
const FAILED: SignInEvent = { ...SIGN_IN, outcome: 'Failed', ip: null, platform: 'IPhone', browser: 'Safari', currentSession: false };
const LOCK: SignInEvent = { ...FAILED, kind: 'PasswordPathLocked' };
const SIGN_OUT: SignInEvent = { ...SIGN_IN, kind: 'SignOut', method: null, currentSession: false };
const ODD: SignInEvent = { ...SIGN_OUT, kind: 'SomethingNew', platform: 'Unknown', browser: 'Other' };

const pageOf = (
  items: readonly SignInEvent[],
  totalCount = items.length,
  page = 1,
  important?: readonly SignInEvent[],
): SignInEventList => ({
  items,
  totalCount,
  page,
  pageSize: PAGE_SIZE,
  important,
});

describe('ProfileSignInsComponent', () => {
  let fixture: ComponentFixture<ProfileSignInsComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const eventsRequest = (): TestRequest => http.expectOne((request) => request.method === 'GET' && request.url === EVENTS_URL);

  const create = async (
    answer: SignInEventList | null,
    overview: OwnerNotificationOverview | null = ownerNotificationOverviewOf(),
  ): Promise<TestRequest> => {
    TestBed.configureTestingModule({
      imports: [ProfileSignInsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        { provide: OwnerNotificationOverviewService, useValue: { overview: signal(overview).asReadonly() } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfileSignInsComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    const request = eventsRequest();
    if (answer !== null) {
      request.flush(answer);
      await settle(fixture);
    }
    return request;
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('#profile-sign-ins-list li.sign-in'));
  const namesOf = (list: string): string[] =>
    Array.from(host.querySelectorAll(`${list} li.sign-in .sign-in-name`)).map((name) => textOf(name));

  afterEach(() => {
    try {
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('asks for the first page with the page size of the tile', async () => {
    const request = await create(null);

    expect(request.request.params.get('page')).toBe('1');
    expect(request.request.params.get('pageSize')).toBe(String(PAGE_SIZE));
    request.flush(pageOf([]));
  });

  it('lists every step by kind, the outcome of a sign-in, this device, the address and the device in plain words', async () => {
    await create(pageOf([SIGN_IN, FAILED, LOCK, SIGN_OUT, ODD]));

    expect(textOf(host.querySelector('#profile-sign-ins-header'))).toBe('Security: sign-ins');
    const names = rows().map((row) => textOf(row.querySelector('.sign-in-name')));
    expect(names).toEqual(['Sign-in · succeeded (this device)', 'Sign-in · failed', 'Password sign-in locked', 'Sign-out', 'Other step']);
    const details = rows().map((row) => textOf(row.querySelector('.sign-in-detail')));
    expect(details[0]).toContain('· 203.0.113.7 · Windows · Edge');
    expect(details[1]).not.toContain('203.0.113.7');
    expect(details[1]).toContain('· iPhone · Safari');
    expect(details[4]).toContain('· Unknown device · other browser');
  });

  it('names a reminder of the recovery way and a refused cancel with an app code', async () => {
    const reminder: SignInEvent = { ...SIGN_OUT, kind: 'PasskeyAdded', outcome: 'Reminder' };
    const refusedCancel: SignInEvent = { ...FAILED, kind: 'PendingChangesCancelled', method: null };
    await create(pageOf([reminder, refusedCancel]));

    const names = rows().map((row) => textOf(row.querySelector('.sign-in-name')));
    expect(names).toEqual(['Passkey added · reminder', 'Announced changes cancelled · failed']);
  });

  it('shows the row of a notice with its name and time, without a result and a device', async () => {
    const notice: SignInEvent = { ...SIGN_OUT, kind: 'HouseCredentialsChanged', ip: null, platform: 'Unknown', browser: 'Other' };

    await create(pageOf([notice]));

    expect(textOf(rows()[0].querySelector('.sign-in-name'))).toBe(
      'Notice: Credentials changed at the shared sign-in, or signed out everywhere there',
    );
    const detail = textOf(rows()[0].querySelector('.sign-in-detail'));
    expect(detail).toMatch(/\d{2}:\d{2}/);
    expect(detail).not.toContain('·');
  });

  it('sets failed steps and locks apart and leaves the others plain', async () => {
    await create(pageOf([SIGN_IN, FAILED, LOCK, SIGN_OUT]));

    expect(rows().map((row) => [row.classList.contains('failed'), row.classList.contains('lock')])).toEqual([
      [false, false],
      [true, false],
      [false, true],
      [false, false],
    ]);
  });

  it('sends the owner to the other app for the password once the sign-in was handed over', async () => {
    await create(pageOf([]));
    const hint = (): string => textOf(host.querySelector('.sign-ins-hint'));
    expect(hint()).toContain('change your password.');

    TestBed.inject(SessionService).signInAtHouse.set(true);
    await settle(fixture);

    expect(hint()).toContain('change your password at the shared sign-in.');
  });

  it('says so when the log is empty and shows no pagination', async () => {
    await create(pageOf([]));

    expect(textOf(host.querySelector('#profile-sign-ins-empty'))).toBe('No entries yet.');
    expect(rows()).toEqual([]);
    expect(host.querySelector('app-simple-pagination')).toBeNull();
  });

  it('shows the pagination for more than one page and asks for the page chosen', async () => {
    await create(pageOf([SIGN_IN], PAGE_SIZE * 3));

    const links = Array.from(host.querySelectorAll('ngb-pagination a.page-link'));
    (links.find((link) => textOf(link) === '2') as HTMLElement).click();
    await settle(fixture);

    const request = eventsRequest();
    expect(request.request.params.get('page')).toBe('2');
    request.flush(pageOf([SIGN_OUT], PAGE_SIZE * 3, 2));
    await settle(fixture);
    expect(rows().map((row) => textOf(row.querySelector('.sign-in-name')))).toEqual(['Sign-out']);
  });

  it('shows the events that matter above all entries, not paged, also from a later page', async () => {
    const added: SignInEvent = { ...SIGN_OUT, kind: 'PasskeyAdded' };
    await create(pageOf([SIGN_OUT], PAGE_SIZE * 3, 1, [added, SIGN_IN]));

    expect(textOf(host.querySelector('#profile-sign-ins-important-title'))).toBe('Important events');
    expect(textOf(host.querySelector('#profile-sign-ins-important-hint'))).toBe(en['profile.sign-ins.important.hint']);
    expect(textOf(host.querySelector('#profile-sign-ins-all-title'))).toBe('All entries');
    expect(Array.from(host.querySelectorAll('.sign-in-list')).map((list) => list.id)).toEqual([
      'profile-sign-ins-important',
      'profile-sign-ins-list',
    ]);
    expect(namesOf('#profile-sign-ins-important')).toEqual(['Passkey added · succeeded', 'Sign-in · succeeded (this device)']);
    expect(namesOf('#profile-sign-ins-list')).toEqual(['Sign-out']);
    expect(host.querySelectorAll('app-simple-pagination').length).toBe(1);

    const links = Array.from(host.querySelectorAll('ngb-pagination a.page-link'));
    (links.find((link) => textOf(link) === '2') as HTMLElement).click();
    await settle(fixture);
    eventsRequest().flush(pageOf([SIGN_IN], PAGE_SIZE * 3, 2, [added]));
    await settle(fixture);

    expect(namesOf('#profile-sign-ins-important')).toEqual(['Passkey added · succeeded']);
  });

  it('keeps the list of the events that matter in a box that scrolls and takes the focus', async () => {
    await create(pageOf([SIGN_OUT], 1, 1, [SIGN_IN]));

    const list = host.querySelector('#profile-sign-ins-important');
    expect(list?.getAttribute('tabindex')).toBe('0');
    expect(list?.getAttribute('aria-labelledby')).toBe('profile-sign-ins-important-title');
  });

  it.each([
    ['names none', undefined],
    ['has none', []],
  ])('shows one list without headings when the answer %s of the events that matter', async (_, important) => {
    await create(pageOf([SIGN_IN], 1, 1, important));

    expect(Array.from(host.querySelectorAll('.sign-in-list')).map((list) => list.id)).toEqual(['profile-sign-ins-list']);
    expect(host.querySelector('h3')).toBeNull();
    expect(host.querySelector('#profile-sign-ins-list')?.getAttribute('aria-labelledby')).toBe('profile-sign-ins-header');
  });

  it('has the headings of the two lists in the four languages', () => {
    const keys = ['profile.sign-ins.important.title', 'profile.sign-ins.important.hint', 'profile.sign-ins.all.title'];
    for (const catalogue of [de, en, fr, itTexts]) {
      const texts = catalogue as Record<string, string>;
      expect(keys.filter((key) => !texts[key])).toEqual([]);
    }
  });

  it('names a failed load and lists nothing', async () => {
    const request = await create(null);
    request.flush(null, { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    expect(host.querySelector('.load-error')?.getAttribute('role')).toBe('alert');
    expect(textOf(host.querySelector('.load-error'))).not.toBe('');
    expect(rows()).toEqual([]);
  });

  it('shows no error text for a 401, the sign-in page takes over', async () => {
    const request = await create(null);
    request.flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);

    expect(host.querySelector('.load-error')).toBeNull();
  });

  it('warns that security alerts need a recipient when no alert would reach the owner', async () => {
    await create(pageOf([]), ownerNotificationOverviewOf({ securityAlertsReady: false, telegramConfigured: false }));

    const hint = host.querySelector('#profile-sign-ins-alerts-missing');
    expect(hint?.getAttribute('role')).toBe('status');
    expect(textOf(hint)).toContain('Security alerts need a recipient');
    const link = host.querySelector<HTMLAnchorElement>('#profile-sign-ins-notifications-link');
    expect(textOf(link)).toBe('Settings, section «Notifications»');
    expect(link?.getAttribute('href')).toBe('/settings#notifications');
  });

  it('shows no recipient warning while alerts reach the owner or before the overview is read', async () => {
    await create(pageOf([]));
    expect(host.querySelector('#profile-sign-ins-alerts-missing')).toBeNull();
    TestBed.resetTestingModule();

    await create(pageOf([]), null);
    expect(host.querySelector('#profile-sign-ins-alerts-missing')).toBeNull();
  });
});
