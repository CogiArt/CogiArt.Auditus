// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens Distill's speech settings for the hint of Klacks.Common that the local speech service does not answer
 * (KC_SPEECH_SETTINGS_OPENER, provided at the root): it navigates to /settings with the speech section as fragment, where the owner
 * may choose another model; it never changes a setting.
 */
import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { AppPaths, SETTINGS_SPEECH_FRAGMENT } from '../../domain/constants/app-paths.constants';

@Injectable({ providedIn: 'root' })
export class SpeechSettingsOpenerService {
  private readonly router = inject(Router);

  open(): void {
    void this.router.navigate([`/${AppPaths.SETTINGS}`], { fragment: SETTINGS_SPEECH_FRAGMENT });
  }
}
