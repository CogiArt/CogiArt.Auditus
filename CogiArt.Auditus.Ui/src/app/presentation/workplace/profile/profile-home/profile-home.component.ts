// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Profile page of the owner, laid out as the shared sections of the CogiArt.Common library (kc-app-sections): the headline, then the
 * section of all apps and the section "Auditus". The first holds the personal tiles (theme and language: the appearance card of the
 * library; the profile picture) and, below the heading "Anmeldung und Sicherheit" (a plain heading, not collapsible), the password
 * change, the passkeys (internet mode only) and the signed-in devices. The section of Auditus holds the authenticator app and
 * recovery codes, the announced changes and the sign-in log. The tiles wrap on a narrow window. The test of the microphone and the
 * speech recognition is not part of this page: it is a card of the section "Sprache" of the settings. Personal data and messengers of
 * the sister page are left out on purpose (single owner account).
 */
import { KcShellRoleNames } from '@cogiart/common/core';
import { KcAppSectionsComponent } from '@cogiart/common/frame';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AppearanceCardComponent } from '@cogiart/common/appearance/card';
import { TranslateModule } from '@ngx-translate/core';
import { SessionService } from '../../../../application/session/session.service';
import { ProfilePasskeysComponent } from '../profile-passkeys/profile-passkeys.component';
import { ProfileDevicesComponent } from '../profile-devices/profile-devices.component';
import { ProfilePendingChangesComponent } from '../profile-pending-changes/profile-pending-changes.component';
import { ProfileSignInsComponent } from '../profile-sign-ins/profile-sign-ins.component';
import { ProfilePasswordComponent } from '../profile-password/profile-password.component';
import { ProfilePictureComponent } from '../profile-picture/profile-picture.component';
import { ProfileSecondFactorComponent } from '../profile-second-factor/profile-second-factor.component';

@Component({
  selector: 'app-profile-home',
  imports: [KcAppSectionsComponent, TranslateModule, AppearanceCardComponent, ProfilePasswordComponent, ProfileSecondFactorComponent, ProfilePasskeysComponent, ProfilePendingChangesComponent, ProfileDevicesComponent, ProfileSignInsComponent, ProfilePictureComponent],
  templateUrl: './profile-home.component.html',
  styleUrl: './profile-home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileHomeComponent {
  protected readonly role = KcShellRoleNames.LISTEN;
  protected readonly passkeysEnabled = inject(SessionService).passkeysEnabled;
}
