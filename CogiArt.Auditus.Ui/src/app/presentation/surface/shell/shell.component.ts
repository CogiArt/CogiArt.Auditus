// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Frame of every signed-in page: header on top, icon rail on the left (pages, and the profile at its foot), the page in the main area and the footer below. The assistant bar floats above the footer, over the foot of the main area; its code is loaded right after the first render (@defer), so it stays out of the initial bundle. Inside the client shell (Ianus) no page has an input of its own (the shell shows the bar as a window of its own): the frame then only offers the channel setup guide (HostedChannelGuideComponent), reads the state of the voice once (no bar does it, and reading aloud on the pages needs it) and sends changed settings to the other windows. The shell starts the reading of the open notifications for the bell in the header and of the briefing (its line and panel sit at the top of the main area, above the page) and stops both when the frame ends (sign-out). Above the briefing stand the security banners (F47): the warning when no security alert can reach the owner, the notice of what this session's sign-in cancelled, and the changes of the way in that a session signed in with a recovery code announced, with their cancel; they are deferred the same way (right after the first render). Every time the frame opens, it loads the colour theme and the UI language from the server, where they are stored for every device: a stored value wins over the browser's copy, a missing one is sent from it (the server lets the note language follow the UI language unless the owner chose a note language). The CogiArt.Common library (PreferenceSyncService) loads them and shows an error toast itself, through Auditus' toast, for every failed load or write of these two values, also of a change made in the profile.
 */
import { ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { BriefingService } from '../../../application/briefing/briefing.service';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { SettingsAnnouncerService } from '../../../application/shell/settings-announcer.service';
import { ShellWindowService } from '../../../application/shell/shell-window.service';
import { BriefingBannerComponent } from '../briefing/briefing-banner.component';
import { BriefingPanelComponent } from '../briefing/briefing-panel.component';
import { AssistantBarComponent } from '../assistant-bar/assistant-bar.component';
import { HostedChannelGuideComponent } from '../channel-setup/hosted-channel-guide.component';
import { AlertsMissingBannerComponent } from '../security-banners/alerts-missing-banner.component';
import { AnnouncedChangesBannerComponent } from '../security-banners/announced-changes-banner.component';
import { SignInCancelNoticeBannerComponent } from '../security-banners/sign-in-cancel-notice-banner.component';
import { FooterComponent } from '../footer/footer.component';
import { HeaderComponent } from '../header/header.component';
import { NAV_BOTTOM_ITEMS, NAV_ITEMS } from '../nav/nav-items.constants';
import { NavComponent } from '../nav/nav.component';

@Component({
  selector: 'app-shell',
  imports: [
    HeaderComponent,
    NavComponent,
    FooterComponent,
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
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent implements OnInit, OnDestroy {
  private readonly notifications = inject(OwnerNotificationOverviewService);
  private readonly briefing = inject(BriefingService);
  private readonly preferences = inject(PreferenceSyncService);
  private readonly speech = inject(AssistantSpeechService);
  private readonly announcer = inject(SettingsAnnouncerService);

  readonly hosted = inject(ShellWindowService).hosted;
  readonly navItems = NAV_ITEMS;
  readonly navBottomItems = NAV_BOTTOM_ITEMS;

  ngOnInit(): void {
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
