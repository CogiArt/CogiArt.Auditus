// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Composition root of the Auditus web UI: router, HTTP client with its four interceptors (the request-guard header is
 * added before the 401 check sees the request; the step-up on a 403 for a stale sign-in comes after it, so its single repeat carries
 * the header and a 401 of the repeat still ends the session; the recovery way comes last, so the repeat's 202 or restricted 403 is
 * also turned into its toast), the CogiArt.Common library for the colour theme, the UI language and the open explanations (AUDITUS_COGIART_COMMON_CONFIG, and the
 * language of the notification messages following a UI language chosen in the profile), translations from the
 * library's texts merged with Auditus' static language files (Auditus' text wins; only the chosen language, with the build key of
 * src/build-info.ts) and the start of the theme and language preferences. The first page waits until the language file is loaded.
 * The hint of the library that the local speech service does not answer opens the speech section of the settings (SpeechSettingsOpenerService).
 * Inside the client shell every window but the input bar shows the bar's assistant turn (assistantTurnServiceFactory), and the
 * windows keep their sign-in in step (AssistantSessionSyncService).
 * Before the router starts, the setup code of a setup link leaves the address (SetupLinkCodeService).
 * A page that cannot be loaded (after an update the old file names are gone) makes the library load it in full, unless that would
 * lose unsaved input (kcReloadOnChunkError). Library texts that cannot be loaded do not reload anything: they can fail on a page with
 * typed input the library is not told about (a change of the language in the profile).
 */
import { ApplicationConfig, importProvidersFrom, inject, provideAppInitializer } from '@angular/core';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding, withNavigationErrorHandler } from '@angular/router';
import { KC_LANGUAGE_HOOKS, KC_SPEECH_SETTINGS_OPENER, KcLanguageHooks, kcTranslateLoader, provideCogiArtCommon } from '@cogiart/common/core';
import { KC_HELD_ON_APP_SWITCH } from '@cogiart/common/frame';
import { LanguageService } from '@cogiart/common/language';
import { KC_OPENED_API_BASE } from '@cogiart/common/core';
import { kcReloadOnChunkError } from '@cogiart/common/reload';
import { ThemeService } from '@cogiart/common/theme';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { BUILD_INFO_VALUE } from '../build-info';
import { routes } from './app.routes';
import { AssistantSessionSyncService } from './application/assistant/assistant-session-sync.service';
import { assistantTurnServiceFactory } from './application/assistant/assistant-turn-service.factory';
import { AssistantTurnService } from './application/assistant/assistant-turn.service';
import { OwnerNotificationLanguageSyncService } from './application/owner-notifications/owner-notification-language-sync.service';
import { SpeechSettingsOpenerService } from './application/speech/speech-settings-opener.service';
import { setupPlaybookRefreshInterceptor } from './application/setup-playbook/setup-playbook-refresh.interceptor';
import { SetupLinkCodeService } from './application/session/setup-link-code.service';
import { sessionExpiredInterceptor } from './application/session/session-expired.interceptor';
import { OPENED_API_BASE } from './infrastructure/api/opened-api-base.token';
import { AuditusTranslateLoader } from './infrastructure/i18n/auditus-translate-loader';
import { AUDITUS_COGIART_COMMON_CONFIG } from './cogiart-common.config';
import { auditusRequestInterceptor } from './infrastructure/http/auditus-request.interceptor';
import { recoveryWayInterceptor } from './presentation/shared/recovery-way/recovery-way.interceptor';
import { freshSignInInterceptor } from './presentation/shared/step-up-dialog/fresh-sign-in.interceptor';

const createTranslateLoader = (): TranslateLoader =>
  kcTranslateLoader(new AuditusTranslateLoader(inject(HttpClient), BUILD_INFO_VALUE.buildKey));

const notificationLanguageHooks = (): KcLanguageHooks => {
  const notificationLanguage = inject(OwnerNotificationLanguageSyncService);
  return { changed: (language) => notificationLanguage.follow(language) };
};

const speechSettingsOpener = (): (() => void) => {
  const opener = inject(SpeechSettingsOpenerService);
  return () => opener.open();
};

/** Leaving for another app asks first while the assistant holds work. Pending requests alone do not count here. */
function heldOnAppSwitch(): () => boolean {
  const assistant = inject(AssistantTurnService);
  return () => assistant.holdsWork();
}

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes, withComponentInputBinding(), withNavigationErrorHandler(kcReloadOnChunkError)),
    provideHttpClient(
      withInterceptors([
        auditusRequestInterceptor,
        sessionExpiredInterceptor,
        freshSignInInterceptor,
        recoveryWayInterceptor,
        setupPlaybookRefreshInterceptor,
      ]),
    ),
    provideCogiArtCommon(AUDITUS_COGIART_COMMON_CONFIG),
    { provide: OPENED_API_BASE, useFactory: () => inject(KC_OPENED_API_BASE) },
    { provide: KC_LANGUAGE_HOOKS, useFactory: notificationLanguageHooks },
    { provide: KC_SPEECH_SETTINGS_OPENER, useFactory: speechSettingsOpener },
    { provide: AssistantTurnService, useFactory: assistantTurnServiceFactory },
    { provide: KC_HELD_ON_APP_SWITCH, useFactory: heldOnAppSwitch },
    importProvidersFrom(
      TranslateModule.forRoot({
        loader: { provide: TranslateLoader, useFactory: createTranslateLoader },
      }),
    ),
    provideAppInitializer(() => {
      inject(SetupLinkCodeService).capture();
      inject(AssistantSessionSyncService).start();
      inject(ThemeService).start();
      return inject(LanguageService).start();
    }),
  ],
};
