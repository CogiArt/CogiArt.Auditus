// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Provider } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { KC_ERROR_HANDLED_BY_APP, KC_EXPLANATION_EXTRAS, KC_SPOKEN_TOKEN_PREFIXES } from '@cogiart/common/core';
import { RECOVERY_RESTRICTED_HEADER, RECOVERY_RESTRICTED_VALUE } from './domain/constants/recovery-restriction.constants';
import { RecoveryWayHandledError } from './domain/errors/recovery-way-handled.error';
import { AUDITUS_COGIART_COMMON_CONFIG } from './cogiart-common.config';
import { ExplanationExtrasComponent } from './presentation/shared/explanation/explanation-extras.component';
import { recoveryWayInterceptor } from './presentation/shared/recovery-way/recovery-way.interceptor';
import { ToastService } from './presentation/toast/toast.service';
import { englishTranslation, useEnglish } from './testing/translation.testing';

const THEME_URL = '/api/preferences/theme';
const DIMMED = 'dimmed';

describe('AUDITUS_COGIART_COMMON_CONFIG', () => {
  let http: HttpTestingController;
  let showError: ReturnType<typeof vi.spyOn>;

  const setUp = (extra: Provider[] = []): void => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([recoveryWayInterceptor])), provideHttpClientTesting(), englishTranslation(), ...extra],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    showError = vi.spyOn(TestBed.inject(ToastService), 'showError');
  };

  const refuseThemeWriteOnTheRecoveryWay = (): void => {
    TestBed.inject(PreferenceSyncService).changeTheme(DIMMED);
    http
      .expectOne(THEME_URL)
      .flush(null, { status: 403, statusText: 'Forbidden', headers: { [RECOVERY_RESTRICTED_HEADER]: RECOVERY_RESTRICTED_VALUE } });
  };

  afterEach(() => http.verify());

  it('counts the error of the recovery way as handled by Auditus and nothing else', () => {
    setUp();
    const handled = AUDITUS_COGIART_COMMON_CONFIG.errorHandledByApp;

    expect(handled?.(new RecoveryWayHandledError())).toBe(true);
    expect(handled?.(new Error('other'))).toBe(false);
    expect(handled?.(null)).toBe(false);
  });

  it('keeps the eight pseudonym tokens of the server together when the voice reads a text', () => {
    setUp();
    const prefixes = ['NAME', 'MAIL', 'TEL', 'URL', 'IBAN', 'AHV', 'REF', 'ADDR'];

    expect(AUDITUS_COGIART_COMMON_CONFIG.spokenTokenPrefixes).toEqual(prefixes);
    expect(TestBed.inject(KC_SPOKEN_TOKEN_PREFIXES)).toEqual(prefixes);
  });

  it('gives the explanations of the library the speaker and the explain icon of Auditus', () => {
    setUp();

    expect(AUDITUS_COGIART_COMMON_CONFIG.explanationExtras).toBe(ExplanationExtrasComponent);
    expect(TestBed.inject(KC_EXPLANATION_EXTRAS)).toBe(ExplanationExtrasComponent);
  });

  it('shows only the toast of the recovery way when a library write meets it', () => {
    setUp();

    refuseThemeWriteOnTheRecoveryWay();

    expect(showError).toHaveBeenCalledTimes(1);
    expect(String(showError.mock.calls[0][0])).toContain('recovery code');
  });

  it('control: without the predicate the library adds a second toast', () => {
    setUp([{ provide: KC_ERROR_HANDLED_BY_APP, useValue: () => false }]);

    refuseThemeWriteOnTheRecoveryWay();

    expect(showError).toHaveBeenCalledTimes(2);
  });
});
