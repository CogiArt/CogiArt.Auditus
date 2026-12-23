// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The cell "Connected apps" of the AI settings: the library's card and, once the button that creates a code was pressed, one sentence
 * with a link to the notification settings when no security alert reaches the owner, who then would not learn that an app connected.
 * The sentence blocks nothing. While the card shows the connect code, leaving the page asks first; the library's card offers no
 * signal for that, so the cell looks for the card's code field.
 */
import { UnsavedInputService } from '../../../../application/shell/unsaved-input.service';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { KcAppLinkClientsCardComponent } from '@cogiart/common/app-link';
import { TranslateModule } from '@ngx-translate/core';
import { OwnerNotificationSettingsPageService } from '../../../../application/owner-notifications/owner-notification-settings-page.service';
import { AppPaths, SETTINGS_NOTIFICATIONS_FRAGMENT } from '../../../../domain/constants/app-paths.constants';

const CREATE_CODE_BUTTON = '#kc-app-link-create';
const SHOWN_CODE_FIELD = '#kc-app-link-code';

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
  protected readonly settings = this.notifications.settings;
  protected readonly settingsPath = `/${AppPaths.SETTINGS}`;
  protected readonly fragment = SETTINGS_NOTIFICATIONS_FRAGMENT;

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    inject(UnsavedInputService).watch(() => host.querySelector(SHOWN_CODE_FIELD) !== null, inject(DestroyRef));
  }

  protected noteCodeRequest(event: Event): void {
    if (!(event.target instanceof Element) || event.target.closest(CREATE_CODE_BUTTON) === null) return;
    this.codeAsked.set(true);
    this.notifications.load();
  }
}
