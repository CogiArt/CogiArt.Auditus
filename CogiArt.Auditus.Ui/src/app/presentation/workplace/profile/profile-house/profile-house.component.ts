// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile of the profile page in the place of the password and the authenticator tile, for a session that came from a sign-in at
 * another app and for every session once the sign-in was handed over: password, authenticator and recovery codes are changed there.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'app-profile-house',
  imports: [TranslateModule],
  templateUrl: './profile-house.component.html',
  styleUrl: './profile-house.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileHouseComponent {}
