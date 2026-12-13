// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the owner's display preferences on the server: get reads the stored theme and UI language (null while one was not
 * stored), updateTheme and updateLanguage each write their own value alone.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { OwnerPreferences } from '../../domain/models/preferences/owner-preferences.interface';
import { UpdateLanguageRequest } from '../../domain/models/preferences/update-language-request.interface';
import { UpdateThemeRequest } from '../../domain/models/preferences/update-theme-request.interface';

@Injectable({ providedIn: 'root' })
export class DataPreferencesService {
  private readonly http = inject(HttpClient);

  get(): Observable<OwnerPreferences> {
    return this.http.get<OwnerPreferences>(ApiRoutes.PREFERENCES);
  }

  updateTheme(body: UpdateThemeRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.PREFERENCES_THEME, body);
  }

  updateLanguage(body: UpdateLanguageRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.PREFERENCES_LANGUAGE, body);
  }
}
