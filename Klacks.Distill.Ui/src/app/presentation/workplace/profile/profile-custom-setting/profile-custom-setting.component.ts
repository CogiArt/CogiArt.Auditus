// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile with the personal settings of the profile page, built like the sister product's custom-setting card: the colour
 * theme (eight themes) and the UI language, each language named in its own language. A choice applies at once and is
 * stored on the server, so it follows the owner on every device (the browser keeps a copy for the sign-in page); a value
 * outside the lists is ignored. PreferenceSyncService runs the writes of each value one after the other, so the last choice is the
 * one that stays, also when the owner leaves the page at once; the signed-in frame shows its error toast. New notes follow the UI language unless the owner chose a note language (for
 * example through the assistant); the server decides that when it stores the UI language. The notification messages follow
 * the same language: the change is sent for them too, one after the other and silently (best effort).
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { concatMap, Subject } from 'rxjs';
import { LanguageService } from '../../../../application/preferences/language.service';
import { OwnerNotificationLanguageSyncService } from '../../../../application/owner-notifications/owner-notification-language-sync.service';
import { PreferenceSyncService } from '../../../../application/preferences/preference-sync.service';
import { ThemeService } from '../../../../application/preferences/theme.service';
import { THEME_OPTIONS } from '../../../../domain/constants/theme-options.constants';
import { UiLanguage } from '../../../../domain/models/preferences/ui-language.type';
import { CORE_LANGUAGES, LANGUAGE_DISPLAY_NAMES } from '../../../../domain/constants/ui-languages.constants';

@Component({
  selector: 'app-profile-custom-setting',
  imports: [TranslateModule],
  templateUrl: './profile-custom-setting.component.html',
  styleUrl: './profile-custom-setting.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileCustomSettingComponent {
  private readonly themeService = inject(ThemeService);
  private readonly languageService = inject(LanguageService);
  private readonly preferences = inject(PreferenceSyncService);
  private readonly notificationLanguage = inject(OwnerNotificationLanguageSyncService);
  private readonly changes = new Subject<UiLanguage>();

  readonly themes = THEME_OPTIONS;
  readonly languages = CORE_LANGUAGES;
  readonly displayNames = LANGUAGE_DISPLAY_NAMES;
  readonly selectedTheme = this.themeService.theme;
  readonly selectedLanguage = this.languageService.language;

  constructor() {
    const destroyRef = inject(DestroyRef);
    this.changes
      .pipe(
        concatMap((language) => this.notificationLanguage.follow(language)),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe();
  }

  onThemeChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const option = this.themes.find((theme) => theme.value === value);
    if (option) this.preferences.changeTheme(option.value);
  }

  onLanguageChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const language = this.languages.find((code) => code === value);
    if (!language) return;
    this.preferences.changeLanguage(language);
    this.changes.next(language);
  }
}
