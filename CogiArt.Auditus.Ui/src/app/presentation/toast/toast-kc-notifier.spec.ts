// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KC_NOTIFIER } from '@cogiart/common/core';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../testing/bundled-translate-loader.testing';
import { ToastKcNotifier } from './toast-kc-notifier';
import { ToastService } from './toast.service';

const SAVE_ERROR_KEY = 'profile.settings.preferences-save-error';
const SAVED_KEY = 'common.saved';

describe('ToastKcNotifier', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
  });

  afterEach(() => TestBed.resetTestingModule());

  it('is the notifier the library uses in Auditus', () => {
    expect(TestBed.inject(KC_NOTIFIER)).toBe(TestBed.inject(ToastKcNotifier));
  });

  it('shows the translated text of the key as an error toast, never the raw key', () => {
    TestBed.inject(ToastKcNotifier).error(SAVE_ERROR_KEY);

    const toasts = TestBed.inject(ToastService).toasts();
    expect(toasts).toHaveLength(1);
    expect(toasts[0].textOrTpl).toBe(TestBed.inject(TranslateService).instant(SAVE_ERROR_KEY));
    expect(toasts[0].textOrTpl).not.toBe(SAVE_ERROR_KEY);
    expect(toasts[0].classname).toContain('danger');
  });

  it('shows the translated text of the key as a success toast, so "Saved." appears after saving the speech settings', () => {
    const notifier = TestBed.inject(KC_NOTIFIER);

    notifier?.success?.(SAVED_KEY);

    const toasts = TestBed.inject(ToastService).toasts();
    expect(toasts).toHaveLength(1);
    expect(toasts[0].textOrTpl).toBe(TestBed.inject(TranslateService).instant(SAVED_KEY));
    expect(toasts[0].textOrTpl).not.toBe(SAVED_KEY);
    expect(toasts[0].classname).toContain('success');
  });
});
