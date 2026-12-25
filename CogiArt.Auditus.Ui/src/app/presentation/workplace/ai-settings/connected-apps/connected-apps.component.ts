// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The cell "Connected apps" of the AI settings: the library's card and, once the button that creates a code was pressed, one sentence
 * with a link to the notification settings when no security alert reaches the owner, who then would not learn that an app connected.
 * The sentence blocks nothing. Once the sign-in was handed over to another app, the card is locked and a sentence names where link codes
 * are made.
 */
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { KcAppLinkClientsCardComponent } from '@cogiart/common/app-link';
import { TranslateModule } from '@ngx-translate/core';
import { SessionService } from '../../../../application/session/session.service';
import { OwnerNotificationSettingsPageService } from '../../../../application/owner-notifications/owner-notification-settings-page.service';
import { AppPaths, SETTINGS_NOTIFICATIONS_FRAGMENT } from '../../../../domain/constants/app-paths.constants';

const CREATE_CODE_BUTTON = '#kc-app-link-create';

@Component({
  selector: 'app-connected-apps',
  imports: [KcAppLinkClientsCardComponent, RouterLink, TranslateModule],
  providers: [OwnerNotificationSettingsPageService],
  templateUrl: './connected-apps.component.html',
  styleUrl: './connected-apps.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConnectedAppsComponent {
  private readonly notifications = inject(OwnerNotificationSettingsPageService);
  protected readonly codeAsked = signal(false);
  protected readonly atHouse = inject(SessionService).signInAtHouse;
  protected readonly settings = this.notifications.settings;
  protected readonly settingsPath = `/${AppPaths.SETTINGS}`;
  protected readonly fragment = SETTINGS_NOTIFICATIONS_FRAGMENT;

  protected noteCodeRequest(event: Event): void {
    if (!(event.target instanceof Element) || event.target.closest(CREATE_CODE_BUTTON) === null) return;
    this.codeAsked.set(true);
    this.notifications.load();
  }
}
