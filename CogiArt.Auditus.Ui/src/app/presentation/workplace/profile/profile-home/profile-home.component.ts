// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Profile page of the owner, laid out as the shared sections of the CogiArt.Common library (kc-app-sections): the headline, then the
 * section of all apps and the section "Auditus". The first holds the appearance card of the library (theme and language) and the
 * profile picture. The section of Auditus holds, below the heading "Sign-in and security" (a plain heading, not collapsible), the
 * password change, the authenticator app and recovery codes (in their place a single tile that refers to the other app, when the
 * sign-in is there), the passkeys (internet mode only), the signed-in devices, the announced
 * changes, the sign-in log and the log of changes. The test of the microphone and the speech recognition is not part of this page: it is a card of the
 * speech group of the settings. Personal data and messengers of the sister page are left out on purpose (single owner account).
 */
import { KcShellRoleNames } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE, KcAppSectionsComponent, KcHouseNavService } from '@cogiart/common/frame';
import { AppPaths } from '../../../../domain/constants/app-paths.constants';
import { OwnPageOnlyDirective } from '../../../shared/own-page-only/own-page-only.directive';
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { AppearanceCardComponent } from '@cogiart/common/appearance/card';
import { TranslateModule } from '@ngx-translate/core';
import { SessionService } from '../../../../application/session/session.service';
import { ProfilePasskeysComponent } from '../profile-passkeys/profile-passkeys.component';
import { ProfileDevicesComponent } from '../profile-devices/profile-devices.component';
import { ProfileHouseComponent } from '../profile-house/profile-house.component';
import { ProfilePendingChangesComponent } from '../profile-pending-changes/profile-pending-changes.component';
import { ProfileSignInsComponent } from '../profile-sign-ins/profile-sign-ins.component';
import { ProfileChangesComponent } from '../profile-changes/profile-changes.component';
import { ProfilePasswordComponent } from '../profile-password/profile-password.component';
import { ProfilePictureComponent } from '../profile-picture/profile-picture.component';
import { ProfileSecondFactorComponent } from '../profile-second-factor/profile-second-factor.component';

@Component({
  selector: 'app-profile-home',
  imports: [OwnPageOnlyDirective, KcAppSectionsComponent, NgTemplateOutlet, TranslateModule, AppearanceCardComponent, ProfilePasswordComponent, ProfileSecondFactorComponent, ProfilePasskeysComponent, ProfilePendingChangesComponent, ProfileDevicesComponent, ProfileSignInsComponent, ProfileChangesComponent, ProfilePictureComponent, ProfileHouseComponent],
  templateUrl: './profile-home.component.html',
  styleUrl: './profile-home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileHomeComponent {
  protected readonly role = KcShellRoleNames.LISTEN;
  /** Inside a page of several apps that page shows the title, and the sign-in is changed on Auditus' own page. */
  protected readonly framed = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;
  protected readonly securityPage = `/${AppPaths.PROFILE}`;
  protected readonly reads = signal(0);
  /** Inside a house the frame shows only Auditus' own part, so the picture moves into it. */
  protected readonly inHouse = inject(KcHouseNavService).shared;
  protected readonly passkeysEnabled = inject(SessionService).passkeysEnabled;
  private readonly session = inject(SessionService);
  protected readonly signInElsewhere = computed(() => this.session.signInAtHouse() || this.session.derivedSession());

  protected readAgain(): void {
    this.reads.update((count) => count + 1);
  }
}
