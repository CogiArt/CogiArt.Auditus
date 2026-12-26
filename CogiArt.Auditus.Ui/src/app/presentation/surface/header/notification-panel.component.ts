// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Content of the panel under the bell of the shared frame: one line per kind of due situation Auditus reports to its owner (a note
 * deadline today or tomorrow, an account that needs a new sign-in, a fetch failing for hours, the used-up daily token budget) with
 * its count, each a link to the page where it is fixed, then one line about Telegram and a link to the settings of the
 * notifications; with nothing open it says so. The list shows the same generic lines as the messages: counts only, never a name.
 * The data comes from the overview service, which the shell starts; the frame opens and closes the panel.
 * @param linkFollowed - A link of the panel was clicked, so the panel should close
 */
import { ChangeDetectionStrategy, Component, computed, inject, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { LanguageService } from '@cogiart/common/language';
import { AppPaths, SETTINGS_NOTIFICATIONS_FRAGMENT } from '../../../domain/constants/app-paths.constants';
import { OwnerNotificationBellKeys, OwnerNotificationStateKeys } from '../../../domain/constants/owner-notification-error-keys.constants';
import {
  OWNER_NOTIFICATION_KIND_KEYS,
  OWNER_NOTIFICATION_KIND_TARGETS,
  OwnerNotificationChannelState,
} from '../../../domain/constants/owner-notifications.constants';
import { formatTime } from '../../../domain/helpers/date-format.helper';
import { isChannelProblem } from '../../../domain/helpers/owner-notification-channel-status.helper';
import { hasChannelProblem, orderedGroups } from '../../../domain/helpers/owner-notification-overview.helper';

@Component({
  selector: 'app-notification-panel',
  imports: [TranslateModule, RouterLink, FaIconComponent],
  templateUrl: './notification-panel.component.html',
  styleUrl: './notification-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationPanelComponent {
  readonly linkFollowed = output<void>();

  private readonly overviewService = inject(OwnerNotificationOverviewService);
  private readonly uiLanguage = inject(LanguageService).language;

  protected readonly keys = OwnerNotificationBellKeys;
  protected readonly problemIcon = faTriangleExclamation;
  protected readonly settingsPath = `/${AppPaths.SETTINGS}`;
  protected readonly settingsFragment = SETTINGS_NOTIFICATIONS_FRAGMENT;

  protected readonly lines = computed(() =>
    orderedGroups(this.overviewService.overview()).map((group) => ({
      kind: group.kind,
      count: group.count,
      textKey: OWNER_NOTIFICATION_KIND_KEYS[group.kind],
      target: OWNER_NOTIFICATION_KIND_TARGETS[group.kind],
    })),
  );
  protected readonly problem = computed(() => hasChannelProblem(this.overviewService.overview()));
  protected readonly channelLine = computed(() => {
    const overview = this.overviewService.overview();
    if (overview === null) return null;
    if (isChannelProblem(overview.channelState)) {
      const problemKey =
        overview.channelState === OwnerNotificationChannelState.TOKEN_REJECTED
          ? OwnerNotificationStateKeys.TOKEN_REJECTED
          : OwnerNotificationStateKeys.RECIPIENT_UNREACHABLE;
      return { key: problemKey, params: {} };
    }
    if (!overview.telegramConfigured) return { key: OwnerNotificationBellKeys.TELEGRAM_OFF, params: {} };
    if (overview.quietNow) return { key: OwnerNotificationBellKeys.QUIET, params: {} };
    if (overview.nextAllowedUtc !== null) {
      return { key: OwnerNotificationBellKeys.NEXT, params: { time: formatTime(overview.nextAllowedUtc, this.uiLanguage()) } };
    }
    return { key: OwnerNotificationBellKeys.TELEGRAM_ON, params: {} };
  });
}
