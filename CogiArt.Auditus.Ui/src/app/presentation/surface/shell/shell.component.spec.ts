// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { importProvidersFrom, EnvironmentProviders, Provider, signal } from '@angular/core';
import { ComponentFixture, DeferBlockBehavior, DeferBlockState, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { KC_NAV_SYMBOLS, KcAppFrameComponent, KcHouseNavService } from '@cogiart/common/frame';
import { documentWithShell, fakeShell } from '@cogiart/common/testing/fake-shell.testing';
import { KcSessionKindValue, KcSessionRestrictionService, KcShellBridgeService } from '@cogiart/common/core';
import { DOCUMENT } from '@angular/common';
import { By } from '@angular/platform-browser';
import { LanguageService } from '@cogiart/common/language';
import { ProfilePictureService } from '../../../application/profile/profile-picture.service';
import { ThemeService } from '@cogiart/common/theme';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { UiLanguage } from '../../../domain/models/preferences/ui-language.type';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { SessionService } from '../../../application/session/session.service';
import { ownerNotificationOverviewOf } from '../../../testing/owner-notifications.testing';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../toast/toast.service';
import { SIGN_OUT_WAIT_MS } from '../header/sign-out.constants';
import { ShellComponent } from './shell.component';
import { ShellWindowService } from '../../../application/shell/shell-window.service';
import { FakeSpeechApi } from '../../../testing/fake-speech-api.testing';
import { speechTesting } from '../../../testing/speech.testing';

const NO_BRIEFING = { offered: false, sinceUtc: '2026-12-11T08:00:00Z', untilUtc: '2026-12-11T13:00:00Z', newCount: 0, points: [], pauseHours: 3 };

describe('ShellComponent', () => {
  const SETTINGS_URL = '/api/settings';
  const PREFERENCES_URL = '/api/preferences';
  const THEME_URL = '/api/preferences/theme';
  const LANGUAGE_URL = '/api/preferences/language';
  const STORED = { theme: 'light', language: 'en' };
  const THEME_KEY = 'auditus.theme';
  const LANGUAGE_KEY = 'auditus.language';
  const WELCOME_URL = '/api/assistant/welcome';
  const SAVE_ERROR =
    'Your choice applies in this browser but could not be saved on the server. Auditus tries again at the next sign-in in this window; otherwise choose it again later.';
  const LOAD_ERROR = 'Theme and language could not be loaded from the server. Until then, what this browser showed last applies.';
  let shown: ComponentFixture<ShellComponent> | undefined;

  const configure = (extra: (Provider | EnvironmentProviders)[] = []): void => {
    TestBed.configureTestingModule({
      imports: [ShellComponent],
      deferBlockBehavior: DeferBlockBehavior.Manual,
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
        ...extra,
      ],
    });
    TestBed.inject(TranslateService).use('en');
  };

  const render = async (fixture: ComponentFixture<ShellComponent>): Promise<void> => {
    fixture.detectChanges();
    for (const block of await fixture.getDeferBlocks()) await block.render(DeferBlockState.Complete);
  };

  const open = async (answerPreferences = true, briefing: object = NO_BRIEFING): Promise<HTMLElement> => {
    shown?.destroy();
    const fixture = TestBed.createComponent(ShellComponent);
    shown = fixture;
    await render(fixture);
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/assistant/history').flush([]);
    http.match({ method: 'POST', url: WELCOME_URL }).forEach((request) => request.flush(null, { status: 204, statusText: 'No Content' }));
    http.expectOne('/api/owner-notifications/open').flush({ groups: [], channelState: 'NotConfigured', telegramConfigured: false, securityAlertsReady: false, quietNow: false, nextAllowedUtc: null });
    http.match('/api/briefing').forEach((request) => request.flush(briefing));
    if (answerPreferences) http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush(STORED);
    return fixture.nativeElement as HTMLElement;
  };

  const create = async (): Promise<HTMLElement> => {
    configure();
    return open();
  };

  beforeEach(() => globalThis.localStorage.clear());

  it('shows the briefing line above the page when the server offers it, and only then', async () => {
    configure();
    const offered = await open(true, { ...NO_BRIEFING, offered: true, newCount: 3 });
    shown?.detectChanges();
    expect(offered.querySelector('main #briefing-banner')?.textContent).toContain('3');

    const quiet = await open();
    shown?.detectChanges();
    expect(quiet.querySelector('#briefing-banner')).toBeNull();
  });

  afterEach(() => {
    shown = undefined;
    TestBed.resetTestingModule();
    globalThis.localStorage.clear();
  });

  describe('the settings sections for a house', () => {
    const IDS = ['ai', 'speech', 'accounts', 'polling', 'notifications', 'mcp', 'vault', 'security'];

    /** The library's fake shell view has no navigator, which the language service reads. */
    const documentOf = (shell: ReturnType<typeof fakeShell>): Document => {
      Object.assign(shell.view, { navigator: globalThis.navigator });
      return documentWithShell(shell);
    };

    const ROUTES = [{ path: 'settings', children: [] }, { path: 'profile', children: [] }];

    afterEach(() => vi.restoreAllMocks());

    it('are named to the frame, and a browser tab stays as it was: own links, nothing sent to a shell', async () => {
      const navigate = vi.spyOn(KcShellBridgeService.prototype, 'navigate');
      const signal = vi.spyOn(KcShellBridgeService.prototype, 'signal');
      configure();
      const host = await open();
      shown?.detectChanges();

      const frame = shown?.debugElement.query(By.directive(KcAppFrameComponent)).componentInstance as KcAppFrameComponent;
      expect(frame.sharedInHouse()).toBe(true);
      expect(frame.settingsSections().map((section) => section.id)).toEqual(IDS);
      expect(TestBed.inject(KcHouseNavService).shared()).toBe(false);
      expect(host.querySelector('#kc-frame-nav-settings')?.getAttribute('href')).toBe('/settings');
      expect(host.querySelector('#kc-frame-nav-profile')?.getAttribute('href')).toBe('/profile');
      expect(host.querySelector('kc-settings-outline')).toBeNull();
      expect(navigate).not.toHaveBeenCalled();
      // The frame's jump service calls start() in every page; without a webview it must neither listen nor send.
      expect(signal).not.toHaveBeenCalled();
      expect(TestBed.inject(KcShellBridgeService).listening()).toBe(false);
    });

    it('stay inside Auditus in a shell without a house: gear and profile open its own pages and nothing is reported', async () => {
      vi.useFakeTimers();
      try {
        const shell = fakeShell(2, true);
        configure([provideRouter(ROUTES), { provide: DOCUMENT, useValue: documentOf(shell) }]);
        const fixture = TestBed.createComponent(ShellComponent);
        shown = fixture;
        fixture.detectChanges();
        await vi.advanceTimersByTimeAsync(500);
        fixture.detectChanges();
        const host = fixture.nativeElement as HTMLElement;

        for (const page of ['settings', 'profile']) {
          host.querySelector<HTMLElement>(`#kc-frame-nav-${page}`)!.click();
          await vi.advanceTimersByTimeAsync(500);
          expect(TestBed.inject(Router).url).toBe(`/${page}`);
        }

        expect(TestBed.inject(KcHouseNavService).shared()).toBe(false);
        expect(shell.navigations.filter((address) => address.startsWith('/__shell/nav') || address.startsWith('/__shell/open'))).toEqual([]);
        expect(host.querySelector('kc-settings-outline')).toBeNull();
      } finally {
        vi.useRealTimers();
      }
    });

    it('are reported to a house with their texts, the pages with their symbols, and settings and profile of the rail lead there', async () => {
      vi.useFakeTimers();
      try {
        const shell = fakeShell(2, true, undefined, undefined, undefined, true);
        configure([{ provide: DOCUMENT, useValue: documentOf(shell) }]);
        const fixture = TestBed.createComponent(ShellComponent);
        shown = fixture;
        fixture.detectChanges();
        await vi.advanceTimersByTimeAsync(500);
        fixture.detectChanges();

        expect(TestBed.inject(KcHouseNavService).shared()).toBe(true);
        const reports = shell.navigations.filter((address) => address.startsWith('/__shell/nav#'));
        const items = JSON.parse(decodeURIComponent(reports.at(-1)!.split('#')[1])).items as { id: string; icon: string; group?: string }[];
        expect(items.filter((item) => item.group === 'settings').map((item) => item.id)).toEqual(IDS);
        const pages = items.filter((item) => item.group === undefined);
        expect(pages.map((item) => [item.id, item.icon])).toEqual([['notes', 'notes'], ['messages', 'tray'], ['run', 'refresh']]);
        expect(pages.every((item) => item.icon in KC_NAV_SYMBOLS)).toBe(true);
        (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('#kc-frame-nav-settings')!.click();
        expect(shell.navigations).toContain('/__shell/open?role=home&page=settings&top=0');
      } finally {
        vi.useRealTimers();
      }
    });
  });

  it('sits in the shared frame: header, rail, the page outlet in the main area and the footer', async () => {
    const host = await create();

    expect(host.querySelector('kc-app-frame header.kc-frame-header')).not.toBeNull();
    expect(host.querySelector('kc-app-frame nav.kc-frame-nav')).not.toBeNull();
    expect(host.querySelector('main#main-content router-outlet')).not.toBeNull();
    expect(host.querySelector('kc-app-frame footer.kc-frame-footer')).not.toBeNull();
    expect(host.querySelector('.kc-bar-role-listen')).not.toBeNull();
    expect(host.querySelector('kc-app-frame')?.hasAttribute('role')).toBe(false);
  });

  it('offers the other apps of the shared sign-in in the menu at its symbol once the owner signs in at the house', async () => {
    configure();
    TestBed.inject(KcSessionRestrictionService).setKind(KcSessionKindValue.HOUSE);
    const host = await open();

    TestBed.inject(HttpTestingController)
      .expectOne('/api/app-link/sign-in/apps')
      .flush({
        apps: [
          { name: 'Dictor', role: 'write', origin: 'https://dictor.example' },
          { name: 'Ianus', role: 'house', origin: 'https://house.example' },
        ],
      });
    shown?.detectChanges();

    expect(host.querySelector('header .kc-app-menu-toggle')).not.toBeNull();
    const signs = Array.from(host.querySelectorAll('header .kc-app-menu-item'));
    expect(signs.map((sign) => sign.getAttribute('href'))).toEqual([null, 'https://dictor.example/', 'https://house.example/settings']);
    expect(signs[0].getAttribute('aria-label')).toContain('Auditus');
    expect(host.querySelector('#kc-frame-nav-settings')?.getAttribute('href')).toBe('https://house.example/settings');
    expect(host.querySelector('#kc-frame-nav-profile')?.getAttribute('href')).toBe('https://house.example/profile');
  });

  it('starts reading the open notifications once, for the bell in the header', async () => {
    const host = await create();

    expect(host.querySelector('header .kc-frame-bell')).not.toBeNull();
  });

  it('stops reading the open notifications when the frame ends, and reads again for the next sign-in', async () => {
    const host = await create();
    expect(host).not.toBeNull();
    TestBed.resetTestingModule();
    configure();

    const again = await open();

    expect(again.querySelector('.kc-frame-bell')).not.toBeNull();
  });

  it('carries the assistant bar outside the page outlet, so it stays on every page', async () => {
    const host = await create();

    expect(host.querySelector('app-assistant-bar')).not.toBeNull();
    expect(host.querySelector('main#main-content app-assistant-bar')).toBeNull();
  });

  it('asks for the start greeting once per page view: not again for a new frame in the same view (a new sign-in), but again after a reload', async () => {
    configure();
    const http = TestBed.inject(HttpTestingController);
    const first = TestBed.createComponent(ShellComponent);
    await render(first);
    expect(http.match({ method: 'POST', url: WELCOME_URL })).toHaveLength(1);
    first.destroy();

    const second = TestBed.createComponent(ShellComponent);
    await render(second);
    expect(http.match({ method: 'POST', url: WELCOME_URL })).toHaveLength(0);
    second.destroy();

    TestBed.resetTestingModule();
    configure();
    await render(TestBed.createComponent(ShellComponent));
    expect(TestBed.inject(HttpTestingController).match({ method: 'POST', url: WELCOME_URL })).toHaveLength(1);
  });

  it('shows the pages at the top of the rail and the profile above the settings at its foot', async () => {
    const host = await create();
    shown?.detectChanges();

    const links = (selector: string) => Array.from(host.querySelectorAll(`${selector} a`)).map((link) => [link.getAttribute('href'), link.getAttribute('aria-label')]);
    expect(links('.kc-frame-nav-main')).toEqual([
      ['/notes', 'Notes'],
      ['/messages', 'Stored and given up'],
      ['/run', 'Pass'],
    ]);
    expect(links('.kc-frame-nav-foot')).toEqual([
      ['/profile', 'Profile'],
      ['/settings', 'Settings'],
    ]);
    expect(host.querySelector('.kc-frame-nav-main app-icon-notes')).not.toBeNull();
  });

  it('labels the rail, the footer and the logo in the chosen language', async () => {
    const host = await create();

    TestBed.inject(TranslateService).use('de');
    shown?.detectChanges();

    expect(host.querySelector('.kc-frame-nav-main a')?.getAttribute('aria-label')).toBe('Notizen');
    expect(host.querySelector('.kc-frame-footer a')?.textContent?.trim()).toBe('Impressum');
    expect(host.querySelector('a.kc-frame-logo')?.getAttribute('aria-label')).toBe('Auditus – Übersicht');
  });

  it('shows the role ear in one ring as a link to the dashboard, named "Auditus – Overview"', async () => {
    const host = await create();
    shown?.detectChanges();

    const logo = host.querySelector('a.kc-frame-logo');
    expect(logo?.getAttribute('href')).toBe('/dashboard');
    expect(logo?.getAttribute('aria-label')).toBe('Auditus – Overview');
    expect(logo?.querySelectorAll('.kc-frame-logo-ring')).toHaveLength(1);
    expect(logo?.querySelectorAll('.kc-frame-logo-ring circle.logo-ring')).toHaveLength(0);
    expect(logo?.querySelector('.kc-frame-logo-ring svg')).not.toBeNull();
  });

  it('links imprint, privacy and the source code of the running version in the footer', async () => {
    const host = await create();
    shown?.detectChanges();

    const links = Array.from(host.querySelectorAll('.kc-frame-footer a'));
    expect(links.map((link) => link.textContent?.trim())).toEqual(['Legal notice', 'Privacy policy', 'Source code (AGPL-3.0)']);
    expect(links.map((link) => link.getAttribute('href')).slice(0, 2)).toEqual(['/imprint', '/privacy']);
    expect(links[2].getAttribute('href')).toBe(SOURCE_CODE_URL);
    expect(links[2].getAttribute('rel')).toBe('noopener noreferrer');
    expect(links[2].getAttribute('target')).toBe('_blank');
  });

  it('shows the bell before the sign-out, and neither a filter nor a language or theme button', async () => {
    const host = await create();

    const actions = Array.from(host.querySelectorAll('.kc-frame-actions button')).map((button) => button.className);
    expect(actions).toEqual(['kc-frame-bell', 'kc-frame-sign-out']);
    expect(host.querySelector('.kc-frame-filter')).toBeNull();
  });

  it('keeps the place of the search, invisible and out of reach, on a page without one', async () => {
    const host = await create();

    const place = host.querySelector('.kc-frame-search');
    expect(place?.classList.contains('kc-frame-concealed')).toBe(true);
    expect(place?.hasAttribute('inert')).toBe(true);
  });

  it('leaves the filter of the frame out, because a hidden one takes a row of its own on a narrow window', async () => {
    const host = await create();

    expect(host.querySelector('.kc-frame-filter')).toBeNull();
  });

  it('shows the profile picture in the rail instead of the user icon', async () => {
    configure([{ provide: ProfilePictureService, useValue: { url: signal('/api/profile-picture?v=1') } }]);
    const host = await open();
    shown?.detectChanges();

    const picture = host.querySelector<HTMLImageElement>('#kc-frame-nav-profile img');
    expect(picture?.getAttribute('src')).toBe('/api/profile-picture?v=1');
  });

  it('keeps room below the page for the floating bar', async () => {
    const host = await create();

    expect(host.querySelector('main')?.classList).toContain('kc-frame-main-bar-space');
  });

  describe('preferences', () => {
    const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl as string);

    it('loads theme and language from the server when the frame opens and takes the stored values over', async () => {
      configure();
      TestBed.inject(LanguageService).language.set('fr' satisfies UiLanguage);

      await open(false);
      const http = TestBed.inject(HttpTestingController);
      http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'oled', language: 'it' });

      expect(TestBed.inject(ThemeService).theme()).toBe('oled');
      expect(TestBed.inject(LanguageService).language()).toBe('it');
      expect(globalThis.localStorage.getItem(THEME_KEY)).toBe('oled');
      expect(globalThis.localStorage.getItem(LANGUAGE_KEY)).toBe('it');
      http.expectNone(THEME_URL);
      http.expectNone(LANGUAGE_URL);
      http.expectNone(SETTINGS_URL);
      expect(toastTexts()).toEqual([]);
    });

    it('sends the values of this browser at the first sign-in, when the server holds none yet', async () => {
      configure();
      TestBed.inject(ThemeService).setTheme('blue');
      TestBed.inject(LanguageService).language.set('fr' satisfies UiLanguage);

      await open(false);
      const http = TestBed.inject(HttpTestingController);
      http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: null, language: null });

      const theme = http.expectOne({ method: 'PUT', url: THEME_URL });
      const language = http.expectOne({ method: 'PUT', url: LANGUAGE_URL });
      expect(theme.request.body).toEqual({ theme: 'blue' });
      expect(language.request.body).toEqual({ language: 'fr' });
      theme.flush(null, { status: 204, statusText: 'No Content' });
      language.flush(null, { status: 204, statusText: 'No Content' });
      expect(TestBed.inject(ThemeService).theme()).toBe('blue');
      expect(toastTexts()).toEqual([]);
    });

    it('keeps the values of this browser and shows an error toast when the server cannot be read', async () => {
      configure();
      TestBed.inject(ThemeService).setTheme('warm');

      await open(false);
      TestBed.inject(HttpTestingController).expectOne({ method: 'GET', url: PREFERENCES_URL }).flush(null, { status: 500, statusText: 'Error' });

      expect(TestBed.inject(ThemeService).theme()).toBe('warm');
      expect(toastTexts()).toEqual([LOAD_ERROR]);
    });

    it('shows an error toast when a change of the profile cannot be stored', async () => {
      configure();
      await open();

      TestBed.inject(PreferenceSyncService).changeTheme('dimmed');
      TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: THEME_URL }).flush(null, { status: 500, statusText: 'Error' });

      expect(TestBed.inject(ThemeService).theme()).toBe('dimmed');
      expect(toastTexts()).toEqual([SAVE_ERROR]);
    });

    it('says nothing when the session has ended (401)', async () => {
      configure();
      await open(false);
      TestBed.inject(HttpTestingController).expectOne({ method: 'GET', url: PREFERENCES_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(toastTexts()).toEqual([]);
    });
  });

  describe('inside the client shell', () => {
    it('has no input bar and offers the channel setup guide from the page frame', async () => {
      configure([{ provide: ShellWindowService, useValue: { hosted: true, usesMirror: true } }]);
      TestBed.inject(Router).navigated = true;
      const fixture = TestBed.createComponent(ShellComponent);
      shown = fixture;
      await render(fixture);
      const host = fixture.nativeElement as HTMLElement;

      expect(host.querySelector('app-assistant-bar')).toBeNull();
      expect(host.querySelector('app-channel-setup-bubble')).not.toBeNull();
      expect(host.querySelector('main')?.classList).not.toContain('kc-frame-main-bar-space');
      TestBed.inject(HttpTestingController).expectOne({ method: 'POST', url: '/api/channel-setup/auto-open?atStart=true' });
    });
  });

  it('reads the voice state once inside the client shell, so the pages can read aloud', async () => {
    const api = new FakeSpeechApi();
    const voice = vi.spyOn(api, 'voiceStatus');
    configure([{ provide: ShellWindowService, useValue: { hosted: true, usesMirror: true } }, ...speechTesting(api)]);
    TestBed.inject(Router).navigated = true;
    const fixture = TestBed.createComponent(ShellComponent);
    shown = fixture;

    await render(fixture);

    expect(voice).toHaveBeenCalledOnce();
  });

  it('keeps the input bar in a plain browser', async () => {
    const host = await create();

    expect(host.querySelector('app-assistant-bar')).not.toBeNull();
    expect(host.querySelector('app-hosted-channel-guide')).toBeNull();
  });

  describe('the bell', () => {
    const group = (count: number) => ({ kind: 'DeadlineSoon', count, firstDueUtc: '2026-12-03T08:00:00Z', reported: false });

    const openWith = async (change: object): Promise<HTMLElement> => {
      configure();
      const fixture = TestBed.createComponent(ShellComponent);
      shown = fixture;
      await render(fixture);
      const http = TestBed.inject(HttpTestingController);
      http.expectOne('/api/owner-notifications/open').flush(ownerNotificationOverviewOf(change));
      fixture.detectChanges();
      return fixture.nativeElement as HTMLElement;
    };

    const bell = (host: HTMLElement) => host.querySelector('.kc-frame-bell') as HTMLButtonElement;
    const panel = (host: HTMLElement) => host.querySelector('.kc-frame-bell-panel');
    const click = (element: Element | null) => {
      (element as HTMLElement).click();
      shown?.detectChanges();
    };

    it('has no badge when nothing is open, and no panel before the click', async () => {
      const host = await openWith({});

      expect(host.querySelector('.kc-frame-badge')).toBeNull();
      expect(bell(host).getAttribute('aria-label')).toBe('Notifications');
      expect(bell(host).getAttribute('aria-expanded')).toBe('false');
      expect(panel(host)).toBeNull();
    });

    it('sums the open kinds into the badge and keeps the word "open" for screen readers', async () => {
      const host = await openWith({ groups: [group(4)] });

      expect(host.querySelector('.kc-frame-badge')?.textContent?.trim()).toBe('4');
      expect(bell(host).getAttribute('aria-label')).toBe('Notifications, 4 open');
    });

    it('says in its name that the channel has a problem, and marks the channel line with a warning symbol', async () => {
      const host = await openWith({ channelState: 'TokenRejected' });

      expect(bell(host).classList).toContain('kc-frame-bell-problem');
      expect(bell(host).getAttribute('aria-label')).toContain('there is a problem');
      click(bell(host));
      expect(panel(host)?.querySelector('#header-notifications-channel .bell-channel-symbol')).not.toBeNull();
    });

    it('opens the list with the channel state, and closes it with the icon, Escape, a click outside and a click on a link', async () => {
      const host = await openWith({ groups: [group(1)] });
      vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

      click(bell(host));
      expect(panel(host)?.querySelector('#header-notifications-channel')?.textContent?.trim()).toBe('Telegram is ready.');
      click(bell(host));
      expect(panel(host)).toBeNull();

      click(bell(host));
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      shown?.detectChanges();
      expect(panel(host)).toBeNull();

      click(bell(host));
      click(document.body);
      expect(panel(host)).toBeNull();

      click(bell(host));
      click(panel(host)?.querySelector('.bell-link') ?? null);
      expect(panel(host)).toBeNull();
    });
  });

  describe('sign out', () => {
    const LOGOUT = '/api/session/logout';
    const SECOND_FACTOR = '/api/session/second-factor';

    const answer = (result: Promise<unknown>) => {
      const configureDialog = vi.fn();
      const openSpy = vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({
        componentInstance: { configure: configureDialog },
        result,
        dismiss: vi.fn(),
      } as unknown as NgbModalRef);
      return { openSpy, configureDialog };
    };

    const settled = async (): Promise<void> => {
      await shown?.whenStable();
      shown?.detectChanges();
    };

    const button = (host: HTMLElement) => host.querySelector('.kc-frame-sign-out') as HTMLButtonElement;

    const answerSecondFactor = (totpEnabled: boolean): void =>
      TestBed.inject(HttpTestingController).expectOne(SECOND_FACTOR).flush({ totpEnabled });

    const ask = async (host: HTMLElement, openSpy: ReturnType<typeof answer>['openSpy'], totpEnabled = false): Promise<void> => {
      button(host).click();
      answerSecondFactor(totpEnabled);
      await vi.waitFor(() => expect(openSpy).toHaveBeenCalled());
      // Not until the page is stable: the time limit of a sign-out that is still unanswered keeps it from that.
      await new Promise((resolve) => setTimeout(resolve));
      shown?.detectChanges();
    };

    it('is named for screen readers and drawn as an icon only', async () => {
      const host = await create();

      expect(button(host).getAttribute('aria-label')).toBe('Sign out on this device; other devices stay signed in');
      expect(button(host).textContent?.trim()).toBe('');
      expect(button(host).querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    });

    it('asks first, then signs out and opens the sign-in page', async () => {
      const host = await create();
      const { openSpy, configureDialog } = answer(Promise.resolve(true));
      const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const session = TestBed.inject(SessionService);
      session.state.set('SignedIn');

      await ask(host, openSpy);

      expect(openSpy.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configureDialog).toHaveBeenCalledWith({
        titleKey: 'header.sign-out',
        message: TestBed.inject(TranslateService).instant('header.sign-out-question'),
        confirmKey: 'header.sign-out',
      });
      TestBed.inject(HttpTestingController).expectOne({ method: 'POST', url: LOGOUT }).flush(null, { status: 204, statusText: 'No Content' });
      await settled();

      expect(session.state()).toBe('SignedOut');
      expect(navigateByUrl).toHaveBeenCalledWith('/login');
    });

    it('names the code besides the password when the authenticator app is set up', async () => {
      const host = await create();
      const { openSpy, configureDialog } = answer(Promise.reject(new Error('dismissed')));

      await ask(host, openSpy, true);

      expect(configureDialog).toHaveBeenCalledWith(
        expect.objectContaining({ message: TestBed.inject(TranslateService).instant('header.sign-out-question-totp') }),
      );
    });

    it('names the other app once the sign-in was handed over', async () => {
      const host = await create();
      const { openSpy, configureDialog } = answer(Promise.reject(new Error('dismissed')));
      TestBed.inject(SessionService).signInAtHouse.set(true);

      await ask(host, openSpy);

      expect(configureDialog).toHaveBeenCalledWith(
        expect.objectContaining({ message: TestBed.inject(TranslateService).instant('header.sign-out-question-at-house') }),
      );
    });

    it('does nothing when the question is cancelled', async () => {
      const host = await create();
      const { openSpy } = answer(Promise.reject(new Error('dismissed')));

      await ask(host, openSpy);

      TestBed.inject(HttpTestingController).expectNone(LOGOUT);
    });

    it('stays signed in and says so when the sign-out did not reach the API', async () => {
      const host = await create();
      const { openSpy } = answer(Promise.resolve(true));
      const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const showError = vi.spyOn(TestBed.inject(ToastService), 'showError');
      const session = TestBed.inject(SessionService);
      session.state.set('SignedIn');

      await ask(host, openSpy);
      TestBed.inject(HttpTestingController).expectOne(LOGOUT).error(new ProgressEvent('error'), { status: 0, statusText: '' });
      await settled();

      expect(showError).toHaveBeenCalledWith(TestBed.inject(TranslateService).instant('header.sign-out-failed'));
      expect(navigateByUrl).not.toHaveBeenCalled();
      expect(session.state()).toBe('SignedIn');
    });

    describe('when the API says nothing or cannot say it', () => {
      const passes = async (ms: number): Promise<void> => {
        await vi.advanceTimersByTimeAsync(ms);
        shown?.detectChanges();
      };
      const totpQuestion = () => expect.objectContaining({ message: TestBed.inject(TranslateService).instant('header.sign-out-question-totp') });
      beforeEach(async () => void (await import('../../shared/confirm-dialog/confirm-dialog.component')));
      afterEach(() => vi.useRealTimers());

      it('asks after a while without knowing the second factor, and then names the code too', async () => {
        const host = await create();
        const { openSpy, configureDialog } = answer(Promise.reject(new Error('dismissed')));
        vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval'] });
        button(host).click();
        const factor = TestBed.inject(HttpTestingController).expectOne(SECOND_FACTOR);
        await passes(SIGN_OUT_WAIT_MS - 1);
        expect(openSpy).not.toHaveBeenCalled();
        await passes(1);

        await vi.waitFor(() => expect(configureDialog).toHaveBeenCalledWith(totpQuestion()));
        expect(factor.cancelled).toBe(true);
      });

      it('names the code too when the second factor cannot be read', async () => {
        const host = await create();
        const { openSpy, configureDialog } = answer(Promise.reject(new Error('dismissed')));
        button(host).click();
        TestBed.inject(HttpTestingController).expectOne(SECOND_FACTOR).flush(null, { status: 503, statusText: 'x' });
        await vi.waitFor(() => expect(openSpy).toHaveBeenCalled());

        expect(configureDialog).toHaveBeenCalledWith(totpQuestion());
      });

      it('says that the owner may still be signed in when the sign-out is not answered, and follows a late answer', async () => {
        const host = await create();
        const { openSpy } = answer(Promise.resolve(true));
        const showError = vi.spyOn(TestBed.inject(ToastService), 'showError').mockImplementation(() => undefined);
        const session = TestBed.inject(SessionService);
        session.state.set('SignedIn');
        vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval'] });
        button(host).click();
        answerSecondFactor(false);
        await vi.waitFor(() => expect(openSpy).toHaveBeenCalled());
        await passes(0);
        const logout = TestBed.inject(HttpTestingController).expectOne(LOGOUT);
        const late = TestBed.inject(TranslateService).instant('header.sign-out-failed');
        await passes(SIGN_OUT_WAIT_MS - 200);
        expect(showError).not.toHaveBeenCalled();
        expect(button(host).disabled).toBe(true);
        await passes(200);

        expect(showError).toHaveBeenCalledExactlyOnceWith(late);
        expect(button(host).disabled).toBe(false);
        expect(session.state()).toBe('SignedIn');
        expect(logout.cancelled).toBe(false);

        logout.flush(null, { status: 204, statusText: 'No Content' });
        expect(session.state()).toBe('SignedOut');
      });
    });

    describe('when the answer comes after the wait', () => {
      const LATE_BY_MS = 3000;
      const passes = async (ms: number): Promise<void> => {
        await vi.advanceTimersByTimeAsync(ms);
        shown?.detectChanges();
      };
      beforeEach(async () => void (await import('../../shared/confirm-dialog/confirm-dialog.component')));
      afterEach(() => vi.useRealTimers());

      const start = async () => {
        const host = await create();
        const { openSpy } = answer(Promise.resolve(true));
        const router = TestBed.inject(Router);
        let page = '/';
        vi.spyOn(router, 'url', 'get').mockImplementation(() => page);
        const navigate = vi.spyOn(router, 'navigateByUrl').mockImplementation((url) => {
          page = url as string;
          return Promise.resolve(true);
        });
        const showError = vi.spyOn(TestBed.inject(ToastService), 'showError').mockImplementation(() => undefined);
        TestBed.inject(SessionService).state.set('SignedIn');
        vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval'] });
        const signOut = async () => {
          openSpy.mockClear();
          button(host).click();
          answerSecondFactor(false);
          await vi.waitFor(() => expect(openSpy).toHaveBeenCalled());
          await passes(0);
          return TestBed.inject(HttpTestingController).expectOne(LOGOUT);
        };
        return { signOut, navigate, showError, goTo: (url: string) => (page = url) };
      };
      const confirm = (request: TestRequest) => request.flush(null, { status: 204, statusText: 'No Content' });

      it('says so after the wait and opens the sign-in page once the API confirms', async () => {
        const { signOut, navigate, showError } = await start();
        const logout = await signOut();

        await passes(SIGN_OUT_WAIT_MS);
        expect(showError).toHaveBeenCalledTimes(1);
        expect(navigate).not.toHaveBeenCalled();
        await passes(LATE_BY_MS);
        confirm(logout);

        expect(navigate).toHaveBeenCalledExactlyOnceWith('/login');
        expect(showError).toHaveBeenCalledTimes(1);
      });

      it('opens the sign-in page exactly once and says nothing when the answer is in time', async () => {
        const { signOut, navigate, showError } = await start();

        confirm(await signOut());
        await passes(SIGN_OUT_WAIT_MS + LATE_BY_MS);

        expect(navigate).toHaveBeenCalledExactlyOnceWith('/login');
        expect(showError).not.toHaveBeenCalled();
      });

      it('says nothing more and stays when the request fails after the wait', async () => {
        const { signOut, navigate, showError } = await start();
        const logout = await signOut();

        await passes(SIGN_OUT_WAIT_MS);
        logout.error(new ProgressEvent('error'), { status: 0, statusText: '' });
        await passes(0);

        expect(showError).toHaveBeenCalledTimes(1);
        expect(navigate).not.toHaveBeenCalled();
      });

      it('ends on the sign-in page without another error when a second try and the first are both confirmed', async () => {
        const { signOut, navigate, showError } = await start();
        const first = await signOut();
        await passes(SIGN_OUT_WAIT_MS);
        const second = await signOut();

        confirm(first);
        confirm(second);
        await passes(SIGN_OUT_WAIT_MS);

        expect(navigate).toHaveBeenCalledExactlyOnceWith('/login');
        expect(showError).toHaveBeenCalledTimes(1);
      });

      it.each(['/login?returnUrl=%2Fprofile', '/setup'])('does not navigate again from %s', async (url) => {
        const { signOut, navigate, goTo } = await start();
        const logout = await signOut();
        await passes(SIGN_OUT_WAIT_MS);
        goTo(url);

        confirm(logout);

        expect(navigate).not.toHaveBeenCalled();
      });
    });

    it('opens no question when the frame ends before the dialog is loaded', async () => {
      const host = await create();
      const { openSpy } = answer(Promise.resolve(true));

      button(host).click();
      const factor = TestBed.inject(HttpTestingController).expectOne(SECOND_FACTOR);
      shown?.destroy();
      expect(factor.cancelled).toBe(true);
      await import('../../shared/confirm-dialog/confirm-dialog.component');
      await new Promise((resolve) => setTimeout(resolve));

      expect(openSpy).not.toHaveBeenCalled();
      TestBed.inject(HttpTestingController).expectNone(LOGOUT);
    });

    it('signs out only once while a sign-out runs', async () => {
      const host = await create();
      const { openSpy } = answer(Promise.resolve(true));

      await ask(host, openSpy);
      expect(button(host).disabled).toBe(true);
      button(host).click();

      const requests = TestBed.inject(HttpTestingController).match(LOGOUT);
      expect(requests.length).toBe(1);
      requests[0].flush(null, { status: 204, statusText: 'No Content' });
    });
  });
});
