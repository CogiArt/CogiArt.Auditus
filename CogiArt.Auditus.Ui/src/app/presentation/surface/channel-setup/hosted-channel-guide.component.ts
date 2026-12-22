// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The channel setup guide inside the client shell, where the pages have no input bar: the guide bubble at the foot of the main
 * area, offered once when the page frame appears, as the bar of the pages does in a plain browser.
 */
import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { ChannelSetupBubbleComponent } from './channel-setup-bubble.component';

@Component({
  selector: 'app-hosted-channel-guide',
  imports: [ChannelSetupBubbleComponent],
  template: '<app-channel-setup-bubble />',
  styleUrl: './hosted-channel-guide.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HostedChannelGuideComponent implements OnInit {
  private readonly guide = inject(ChannelSetupGuideService);

  ngOnInit(): void {
    this.guide.offerAtStart();
  }
}
