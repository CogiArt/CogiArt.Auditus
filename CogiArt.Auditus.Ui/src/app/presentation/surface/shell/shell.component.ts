// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Every signed-in page in the frame of the CogiArt.Common library (kc-app-frame): the logo (the ear of the listening role, a link to
 * the dashboard), the search of the shown page (HeaderSearchService), the page's own header control (HeaderSlotService, the filter
 * menu of the notes page), the bell with the open notifications (NotificationPanelComponent), the sign-out (SignOutService), the rail
 * with the pages and the profile (with the profile picture) and settings at its foot (with a house both lead there, and the frame
 * names it Auditus' own sections, FRAME_SETTINGS_SECTIONS), the page in the main area and the footer with
 * imprint, privacy page and source code. The assistant bar stands beside the frame and floats above the footer, over the foot of the
 * main area, which keeps room for it; its code is loaded right after the first render (@defer), so it stays out of the initial
 * bundle. Inside the client shell (Ianus) no page has an input of its own (the shell shows the bar as a window of its own): the frame
 * then only offers the channel setup guide (HostedChannelGuideComponent), reads the state of the voice once (no bar does it, and
 * reading aloud on the pages needs it) and sends changed settings to the other windows. The shell starts the reading of the open
 * notifications for the bell and of the briefing (its line and panel sit at the top of the main area, above the page) and stops both
 * when the frame ends (sign-out), and lets the client shell open a settings or profile section (KcSectionJumpService). Above the
 * briefing stand the security banners (F47): the warning when no security alert can reach the owner, the notice of what this
 * session's sign-in cancelled, and the changes of the way in that a session signed in with a recovery code announced, with their
 * cancel; they are deferred the same way (right after the first render). Every time the frame opens, it loads the colour theme and
 * the UI language from the server, where they are stored for every device: a stored value wins over the browser's copy, a missing one
 * is sent from it (the server lets the note language follow the UI language unless the owner chose a note language). The
 * CogiArt.Common library (PreferenceSyncService) loads them and shows an error toast itself, through Auditus' toast, for every failed
 * load or write of these two values, also of a change made in the profile. A dialog may stay open while the address changes, so an
 * open dialog counts as input a full reload of the window would lose (reportShellInput).
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnDestroy, OnInit } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterOutlet } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateService } from '@ngx-translate/core';
import { map, merge, scan } from 'rxjs';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { KC_APP_NAME, KcShellRoleNames } from '@cogiart/common/core';
import { KcAppFrameComponent, KcFrameLink, KcFramePage, KcFrameSettingsSection, KcSectionJumpService } from '@cogiart/common/frame';
import { BUILD_INFO_VALUE } from '../../../../build-info';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { ProfilePictureService } from '../../../application/profile/profile-picture.service';
import { BriefingService } from '../../../application/briefing/briefing.service';
import { SettingsAnnouncerService } from '../../../application/shell/settings-announcer.service';
import { reportShellInput } from '../../../application/shell/report-shell-input.helper';
import { ShellWindowService } from '../../../application/shell/shell-window.service';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { SEARCH_MAX_LENGTH } from '../../../domain/constants/search.constants';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { hasChannelProblem, openCount } from '../../../domain/helpers/owner-notification-overview.helper';
import { toSourceCodeUrl } from '../../../domain/helpers/source-code-url.helper';
import { HeaderSearchService } from '../header/header-search.service';
import { HeaderSlotService } from '../header/header-slot.service';
import { NotificationPanelComponent } from '../header/notification-panel.component';
import { SignOutService } from '../header/sign-out.service';
import { BriefingBannerComponent } from '../briefing/briefing-banner.component';
import { BriefingPanelComponent } from '../briefing/briefing-panel.component';
import { AssistantBarComponent } from '../assistant-bar/assistant-bar.component';
import { HostedChannelGuideComponent } from '../channel-setup/hosted-channel-guide.component';
import { AlertsMissingBannerComponent } from '../security-banners/alerts-missing-banner.component';
import { AnnouncedChangesBannerComponent } from '../security-banners/announced-changes-banner.component';
import { SignInCancelNoticeBannerComponent } from '../security-banners/sign-in-cancel-notice-banner.component';
import { NAV_ITEMS } from '../nav/nav-items.constants';
import { FRAME_SETTINGS_SECTIONS } from './settings-sections.constants';

@Component({
  selector: 'app-shell',
  imports: [
    KcAppFrameComponent,
    NotificationPanelComponent,
    AssistantBarComponent,
    HostedChannelGuideComponent,
    AlertsMissingBannerComponent,
    SignInCancelNoticeBannerComponent,
    AnnouncedChangesBannerComponent,
    BriefingBannerComponent,
    BriefingPanelComponent,
    RouterOutlet,
  ],
  templateUrl: './shell.component.html',
  providers: [HeaderSearchService, SignOutService],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent implements OnInit, OnDestroy {
  private readonly notifications = inject(OwnerNotificationOverviewService);
  private readonly briefing = inject(BriefingService);
  private readonly preferences = inject(PreferenceSyncService);
  private readonly speech = inject(AssistantSpeechService);
  private readonly announcer = inject(SettingsAnnouncerService);

  private readonly jumps = inject(KcSectionJumpService);
  private readonly translate = inject(TranslateService);
  private readonly pictures = inject(ProfilePictureService);

  protected readonly search = inject(HeaderSearchService);
  protected readonly slot = inject(HeaderSlotService);
  protected readonly signOut = inject(SignOutService);

  readonly hosted = inject(ShellWindowService).hosted;
  protected readonly appName = inject(KC_APP_NAME);
  protected readonly role = KcShellRoleNames.LISTEN;
  protected readonly dashboardPath = `/${AppPaths.DASHBOARD}`;
  protected readonly searchMaxLength = SEARCH_MAX_LENGTH;
  protected readonly notificationCount = computed(() => openCount(this.notifications.overview()));
  protected readonly notificationProblem = computed(() => hasChannelProblem(this.notifications.overview()));
  protected readonly profilePicture = computed(() => this.pictures.url() ?? '');

  private readonly translations = toSignal(
    merge(this.translate.onLangChange, this.translate.onTranslationChange, this.translate.onDefaultLangChange).pipe(
      map(() => 1),
      scan((count, step) => count + step, 0),
    ),
    { initialValue: 0 },
  );
  protected readonly pages = computed<readonly KcFramePage[]>(() => {
    this.translations();
    return NAV_ITEMS.map(({ id, path, labelKey, icon }) => ({ id, path: `/${path}`, label: this.translate.instant(labelKey), icon }));
  });
  protected readonly settingsSections = computed<readonly KcFrameSettingsSection[]>(() => {
    this.translations();
    return FRAME_SETTINGS_SECTIONS.map(({ id, labelKey, path, fragment }) => ({ id, path, fragment, label: this.translate.instant(labelKey) }));
  });
  protected readonly footerLinks = computed<readonly KcFrameLink[]>(() => {
    this.translations();
    return [
      { id: 'imprint', label: this.translate.instant('footer.imprint'), path: `/${AppPaths.IMPRINT}` },
      { id: 'privacy', label: this.translate.instant('footer.privacy'), path: `/${AppPaths.PRIVACY}` },
      { id: 'source-code', label: this.translate.instant('footer.source-code'), href: toSourceCodeUrl(SOURCE_CODE_URL, BUILD_INFO_VALUE) },
    ];
  });
  protected readonly searchPlaceholder = computed(() => {
    this.translations();
    const page = this.search.page();
    return page === null ? '' : this.translate.instant(page.placeholderKey);
  });

  private readonly openDialogs = toSignal(inject(NgbModal).activeInstances.pipe(map((dialogs) => dialogs.length)), { initialValue: 0 });

  constructor() {
    reportShellInput(() => this.openDialogs() > 0);
  }

  ngOnInit(): void {
    this.jumps.start();
    this.notifications.start();
    this.briefing.start();
    this.preferences.load();
    if (!this.hosted) return;
    this.announcer.start();
    this.speech.refresh();
  }

  ngOnDestroy(): void {
    this.notifications.stop();
    this.briefing.stop();
  }
}
