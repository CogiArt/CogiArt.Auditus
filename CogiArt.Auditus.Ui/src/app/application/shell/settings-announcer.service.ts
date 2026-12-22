// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text window's side of "settings changed": the input bar and the panel read theme, language and the speech choices only when
 * they start, so every later change is sent to them over the bridge, only the values that changed. Nothing is sent for the values
 * the window starts with, and nothing outside a shell window.
 */
import { effect, inject, Injectable, Injector, untracked } from '@angular/core';
import { LanguageService } from '@cogiart/common/language';
import { SpeechInputPreferencesService } from '@cogiart/common/speech/settings/speech-input-preferences.service';
import { SpeechSettingsRevisionService } from '@cogiart/common/speech/settings/speech-settings-revision.service';
import { ThemeService } from '@cogiart/common/theme';
import { AssistantBridgeMessageType } from '../../domain/constants/assistant-bridge.constants';
import { AssistantBridgeSettings } from '../../domain/models/assistant-bridge/assistant-bridge-settings.interface';
import { AssistantBridgeChannel } from '../../infrastructure/broadcast/assistant-bridge.channel';
import { ShellWindowService } from './shell-window.service';

@Injectable({ providedIn: 'root' })
export class SettingsAnnouncerService {
  private readonly channel = inject(AssistantBridgeChannel);
  private readonly theme = inject(ThemeService).theme;
  private readonly language = inject(LanguageService).language;
  private readonly speech = inject(SpeechInputPreferencesService);
  private readonly revision = inject(SpeechSettingsRevisionService).revision;
  private readonly shellWindow = inject(ShellWindowService);
  private readonly injector = inject(Injector);
  private started = false;

  start(): void {
    if (this.started || !this.shellWindow.hosted) return;
    this.started = true;
    this.channel.connect();
    let sent: Required<AssistantBridgeSettings> | null = null;
    effect(
      () => {
        const settings = {
          theme: this.theme(),
          language: this.language(),
          talkMode: this.speech.talkMode(),
          bargeIn: this.speech.bargeIn(),
          pauseMs: this.speech.pauseMs(),
        };
        this.revision();
        const before = sent;
        sent = settings;
        if (before === null) return;
        const changes = Object.fromEntries(Object.entries(settings).filter(([name, value]) => before[name as keyof typeof before] !== value));
        untracked(() => this.channel.post({ type: AssistantBridgeMessageType.SETTINGS_CHANGED, ...changes }));
      },
      { injector: this.injector },
    );
  }
}
