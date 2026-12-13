// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the language of the notification messages follow the UI language chosen in the profile: the server writes the Telegram
 * messages in the language it stores, so a change of the UI language is written there too. The writes run one after the other in a
 * queue of this root service, so the last choice is the one that stays and leaving the page never cancels one. Best effort: a
 * failure (no session, no connection, a refusal) is swallowed and says nothing, because the settings card sends the profile language
 * with every save anyway.
 * @param language - The UI language just chosen
 */
import { inject, Injectable } from '@angular/core';
import { catchError, concatMap, EMPTY, Subject } from 'rxjs';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { DataOwnerNotificationsService } from '../../infrastructure/api/data-owner-notifications.service';

@Injectable({ providedIn: 'root' })
export class OwnerNotificationLanguageSyncService {
  private readonly api = inject(DataOwnerNotificationsService);
  private readonly languages = new Subject<UiLanguage>();

  constructor() {
    this.languages
      .pipe(concatMap((language) => this.api.updateLanguage({ language }).pipe(catchError(() => EMPTY))))
      .subscribe();
  }

  follow(language: UiLanguage): void {
    this.languages.next(language);
  }
}
