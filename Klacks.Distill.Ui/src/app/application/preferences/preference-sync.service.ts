// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the colour theme and the UI language in step with the server (owner decision 2026-12-13): the server holds the owner's values,
 * so they follow the owner on every device, and the browser keeps a copy so that the sign-in page already shows them. load runs when
 * the signed-in frame opens: a value the server holds wins and refreshes the copy; a value it does not hold yet is sent from the copy,
 * so a first sign-in changes nothing visible. changeTheme and changeLanguage apply a choice at once and queue its write. Each value
 * has one queue that lives as long as the app, so its writes run one after the other (the last choice is the one that stays) and
 * leaving a page never cancels one. A value with a write queued or under way is not taken over from a load that answers meanwhile; a
 * value whose last write failed is sent again by the next load of this page instead of being replaced by the server's older value.
 * failures emits the i18n key of the error text of a failed load or write; a 401 emits nothing, because the sign-in page takes over.
 * @param failures - The i18n keys of failed loads and writes, for the signed-in frame to show
 * @param load - Reads the stored values, takes them over or queues the missing ones
 * @param changeTheme - Applies the given theme and queues its write
 * @param changeLanguage - Applies the given UI language and queues its write (the server lets the note language follow)
 */
import { inject, Injectable } from '@angular/core';
import { catchError, concatMap, defer, finalize, map, Observable, of, Subject } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { THEME_OPTIONS } from '../../domain/constants/theme-options.constants';
import { CORE_LANGUAGES } from '../../domain/constants/ui-languages.constants';
import { OwnerPreferences } from '../../domain/models/preferences/owner-preferences.interface';
import { ThemeMode } from '../../domain/models/preferences/theme-mode.type';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { DataPreferencesService } from '../../infrastructure/api/data-preferences.service';
import { statusOf } from '../shared/http-status.helper';
import { LanguageService } from './language.service';
import { ThemeService } from './theme.service';
import { WriteState } from './write-state.interface';

const LOAD_ERROR_KEY = 'profile.settings.preferences-load-error';
const SAVE_ERROR_KEY = 'profile.settings.preferences-save-error';

@Injectable({ providedIn: 'root' })
export class PreferenceSyncService {
  private readonly api = inject(DataPreferencesService);
  private readonly themeService = inject(ThemeService);
  private readonly languageService = inject(LanguageService);
  private readonly themeWrite: WriteState = { pending: 0, failed: false };
  private readonly languageWrite: WriteState = { pending: 0, failed: false };
  private readonly themeQueue = new Subject<ThemeMode>();
  private readonly languageQueue = new Subject<UiLanguage>();
  private readonly failureKeys = new Subject<string>();

  readonly failures: Observable<string> = this.failureKeys.asObservable();

  constructor() {
    this.themeQueue
      .pipe(concatMap((theme) => this.write(this.themeWrite, () => this.api.updateTheme({ theme }))))
      .subscribe((key) => this.report(key));
    this.languageQueue
      .pipe(concatMap((language) => this.write(this.languageWrite, () => this.api.updateLanguage({ language }))))
      .subscribe((key) => this.report(key));
  }

  load(): void {
    this.api
      .get()
      .pipe(
        map((stored): string | null => {
          this.reconcile(stored);
          return null;
        }),
        catchError((error: unknown) => of(errorKeyOf(error, LOAD_ERROR_KEY))),
      )
      .subscribe((key) => this.report(key));
  }

  changeTheme(theme: ThemeMode): void {
    this.themeService.setTheme(theme);
    this.queueTheme(theme);
  }

  changeLanguage(language: UiLanguage): void {
    this.languageService.setLanguage(language);
    this.queueLanguage(language);
  }

  private reconcile(stored: OwnerPreferences): void {
    const theme = THEME_OPTIONS.find((option) => option.value === stored.theme)?.value;
    const language = CORE_LANGUAGES.find((code) => code === stored.language);

    if (this.themeWrite.pending === 0) {
      if (theme && !this.themeWrite.failed) this.themeService.setTheme(theme);
      else this.queueTheme(this.themeService.theme());
    }
    if (this.languageWrite.pending === 0) {
      if (language && !this.languageWrite.failed) this.languageService.setLanguage(language);
      else this.queueLanguage(this.languageService.language());
    }
  }

  private queueTheme(theme: ThemeMode): void {
    this.themeWrite.pending++;
    this.themeQueue.next(theme);
  }

  private queueLanguage(language: UiLanguage): void {
    this.languageWrite.pending++;
    this.languageQueue.next(language);
  }

  private write(state: WriteState, request: () => Observable<void>): Observable<string | null> {
    return defer(request).pipe(
      map((): string | null => {
        state.failed = false;
        return null;
      }),
      catchError((error: unknown) => {
        state.failed = true;
        return of(errorKeyOf(error, SAVE_ERROR_KEY));
      }),
      finalize(() => state.pending--),
    );
  }

  private report(key: string | null): void {
    if (key !== null) this.failureKeys.next(key);
  }
}

function errorKeyOf(error: unknown, key: string): string | null {
  return statusOf(error) === HttpStatus.UNAUTHORIZED ? null : key;
}
