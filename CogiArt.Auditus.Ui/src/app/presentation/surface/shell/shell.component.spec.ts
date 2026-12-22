// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom, Provider } from '@angular/core';
import { ComponentFixture, DeferBlockBehavior, DeferBlockState, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { LanguageService } from '@cogiart/common/language';
import { ThemeService } from '@cogiart/common/theme';
import { UiLanguage } from '../../../domain/models/preferences/ui-language.type';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { ToastService } from '../../toast/toast.service';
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

  const configure = (extra: Provider[] = []): void => {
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

  it('renders header, navigation, the page outlet and footer', async () => {
    const host = await create();

    expect(host.querySelector('app-header')).not.toBeNull();
    expect(host.querySelector('app-nav')).not.toBeNull();
    expect(host.querySelector('main#main-content router-outlet')).not.toBeNull();
    expect(host.querySelector('app-footer')).not.toBeNull();
  });

  it('starts reading the open notifications once, for the bell in the header', async () => {
    const host = await create();

    expect(host.querySelector('app-header app-notification-bell #header-notifications')).not.toBeNull();
  });

  it('stops reading the open notifications when the frame ends, and reads again for the next sign-in', async () => {
    const host = await create();
    expect(host).not.toBeNull();
    TestBed.resetTestingModule();
    configure();

    const again = await open();

    expect(again.querySelector('#header-notifications')).not.toBeNull();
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

  it('puts the profile and below it the settings into the bottom group of the rail, like the sister product', async () => {
    const host = await create();

    const bottom = Array.from(host.querySelectorAll('app-nav .nav-bottom a'));
    expect(bottom.map((link) => link.getAttribute('href'))).toEqual(['/profile', '/settings']);
    expect(bottom[0].getAttribute('aria-label')).toBe('My Profile');
    expect(host.querySelector('app-nav .nav-main a[href="/profile"]')).toBeNull();
    expect(host.querySelector('app-nav .nav-main a[href="/settings"]')).toBeNull();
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
      expect(host.querySelector('.shell-main')?.classList).toContain('shell-main-hosted');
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
});
