// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { WAIT } from '../../../application/polling/wait.token';
import { OwnerNotificationOverview } from '../../../domain/models/owner-notifications/owner-notification-overview.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { ownerNotificationOverviewOf } from '../../../testing/owner-notifications.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { NotificationPanelComponent } from './notification-panel.component';

const OPEN_URL = '/api/owner-notifications/open';
const DUE = '2026-12-03T08:00:00Z';

const group = (kind: 'DeadlineSoon' | 'SignInLost' | 'BudgetUsedUp' | 'FetchFailing' | 'SharedAiPaused', count: number) => ({ kind, count, firstDueUtc: DUE, reported: false });

describe('NotificationPanelComponent', () => {
  let fixture: ComponentFixture<NotificationPanelComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let followed: number;

  const create = async (overview: OwnerNotificationOverview): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [NotificationPanelComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), { provide: WAIT, useValue: new ManualWait().wait }],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(OwnerNotificationOverviewService).start();
    http.expectOne(OPEN_URL).flush(overview);
    fixture = TestBed.createComponent(NotificationPanelComponent);
    host = fixture.nativeElement as HTMLElement;
    followed = 0;
    fixture.componentInstance.linkFollowed.subscribe(() => followed++);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    TestBed.resetTestingModule();
  });

  describe('the list', () => {
    it('says that nothing is urgent', async () => {
      await create(ownerNotificationOverviewOf());

      expect(textOf(host.querySelector('#header-notifications-empty'))).toBe('Nothing urgent.');
    });

    it('has one line per kind in the order of the messages, with the count and no name', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('BudgetUsedUp', 1), group('FetchFailing', 3), group('DeadlineSoon', 2), group('SignInLost', 1)] }));

      expect(Array.from(host.querySelectorAll('.bell-link')).map((link) => textOf(link))).toEqual([
        'Notes with a deadline today or tomorrow: 2',
        'Accounts that need a new sign-in: 1',
        'Fetches failing for hours: 3',
        "Today's AI budget is used up.",
      ]);
    });

    it('links each line to the page where it is fixed, and has the link to the notification settings', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('DeadlineSoon', 1), group('SignInLost', 1), group('FetchFailing', 1), group('BudgetUsedUp', 1)] }));

      expect(Array.from(host.querySelectorAll('.bell-link')).map((link) => link.getAttribute('href'))).toEqual([
        '/notes',
        '/settings#accounts',
        '/settings#accounts',
        '/settings#ai',
      ]);
      expect(host.querySelector('#header-notifications-settings')?.getAttribute('href')).toBe('/settings#notifications');
    });

    it('says that the model of the common settings is paused and links to the AI section', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('SharedAiPaused', 1)] }));

      expect(textOf(host.querySelector('.bell-link'))).toBe('The model from the common settings is paused. Look in the AI section.');
      expect(host.querySelector('.bell-link')?.getAttribute('href')).toBe('/settings#ai');
    });

    it('leaves out a group without a count and a kind it does not know', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('SignInLost', 0), { ...group('DeadlineSoon', 1), kind: 'Other' as 'DeadlineSoon' }] }));

      expect(host.querySelectorAll('.bell-link').length).toBe(0);
      expect(textOf(host.querySelector('#header-notifications-empty'))).toBe('Nothing urgent.');
    });

    it('reports a followed link, so the panel closes, and nothing for a click on its free space', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('DeadlineSoon', 1)] }));
      vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

      host.click();
      expect(followed).toBe(0);
      (host.querySelector('.bell-link') as HTMLElement).click();
      (host.querySelector('#header-notifications-settings') as HTMLElement).click();

      expect(followed).toBe(2);
    });
  });

  describe('the line about Telegram', () => {
    const channel = (): string => textOf(host.querySelector('#header-notifications-channel'));

    it.each([
      [ownerNotificationOverviewOf({ telegramConfigured: false, channelState: 'NotConfigured' }), 'Telegram is not set up.'],
      [ownerNotificationOverviewOf(), 'Telegram is ready.'],
      [ownerNotificationOverviewOf({ quietNow: true }), 'Quiet hours: Telegram messages arrive together in the morning.'],
      [ownerNotificationOverviewOf({ channelState: 'TokenRejected' }), 'Telegram refused the bot token. Nothing is sent until you save a new token.'],
      [
        ownerNotificationOverviewOf({ channelState: 'RecipientUnreachable' }),
        'Telegram cannot reach your chat (bot blocked or chat never started). Nothing is sent until you connect again.',
      ],
    ])('says it for %#', async (overview, text) => {
      await create(overview);

      expect(channel()).toBe(text);
    });

    it('names the time of the next message', async () => {
      await create(ownerNotificationOverviewOf({ nextAllowedUtc: '2026-12-03T10:00:00Z' }));

      expect(channel()).toMatch(/^The next Telegram message comes at .+ at the earliest\.$/);
    });
  });
});
