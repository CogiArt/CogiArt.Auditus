// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Takes over in the input bar and the panel what the owner changed in the text window. At every sign-in the bar loads the theme and
 * language the server keeps, as the text window does; the panel gets them through the shared browser copy. Theme and language are applied, never
 * written to the server (the text window did that). For the speech choices the revision is raised, so the microphone and the voice
 * are read again. Talk mode and interruption are switched off at once; switching them on asks the microphone, so it waits until
 * this window is visible and the microphone is already allowed, else the library would store "off" over the owner's choice.
 * Outside a shell window it does nothing.
 * @param followsSpeech - False for a window without a microphone: it takes over theme and language only
 */
import { DOCUMENT } from '@angular/common';
import { DestroyRef, effect, inject, Injectable, Injector, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { LanguageService } from '@cogiart/common/language';
import { MicrophoneAccessService } from '@cogiart/common/speech/media/microphone-access.service';
import { SpeechInputPreferencesService } from '@cogiart/common/speech/settings/speech-input-preferences.service';
import { SpeechSettingsRevisionService } from '@cogiart/common/speech/settings/speech-settings-revision.service';
import { THEME_OPTIONS, ThemeService } from '@cogiart/common/theme';
import { AssistantBridgeMessageType } from '../../domain/constants/assistant-bridge.constants';
import { AssistantBridgeSettings } from '../../domain/models/assistant-bridge/assistant-bridge-settings.interface';
import { AssistantBridgeChannel } from '../../infrastructure/broadcast/assistant-bridge.channel';
import { SessionService } from '../session/session.service';
import { ShellWindowService } from './shell-window.service';

type SwitchesOn = Pick<AssistantBridgeSettings, 'talkMode' | 'bargeIn'>;

@Injectable({ providedIn: 'root' })
export class SettingsFollowerService {
  private readonly channel = inject(AssistantBridgeChannel);
  private readonly theme = inject(ThemeService);
  private readonly language = inject(LanguageService);
  private readonly speech = inject(SpeechInputPreferencesService);
  private readonly revision = inject(SpeechSettingsRevisionService);
  private readonly microphone = inject(MicrophoneAccessService);
  private readonly shellWindow = inject(ShellWindowService);
  private readonly session = inject(SessionService);
  private readonly preferences = inject(PreferenceSyncService);
  private readonly injector = inject(Injector);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);
  private waiting: SwitchesOn = {};
  private started = false;

  start(followsSpeech = true): void {
    if (this.started || !this.shellWindow.hosted) return;
    this.started = true;
    effect(
      () => {
        if (this.session.state() === 'SignedIn') untracked(() => this.preferences.load());
      },
      { injector: this.injector },
    );
    this.channel.connect();
    this.channel.messages.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((message) => {
      if (message.type !== AssistantBridgeMessageType.SETTINGS_CHANGED) return;
      this.applyLook(message);
      if (followsSpeech) this.applySpeech(message);
    });
    const retry = (): void => void this.switchOn();
    const view = this.document.defaultView;
    view?.addEventListener('focus', retry);
    this.document.addEventListener('visibilitychange', retry);
    this.destroyRef.onDestroy(() => {
      view?.removeEventListener('focus', retry);
      this.document.removeEventListener('visibilitychange', retry);
    });
  }

  private applyLook(settings: AssistantBridgeSettings): void {
    const theme = THEME_OPTIONS.find((option) => option.value === settings.theme)?.value;
    if (theme !== undefined && theme !== this.theme.theme()) this.theme.setTheme(theme);
    const language = this.language.supported(settings.language ?? null);
    if (language !== undefined && language !== this.language.language()) this.language.setLanguage(language);
  }

  private applySpeech({ talkMode, bargeIn, pauseMs }: AssistantBridgeSettings): void {
    if (pauseMs !== undefined && pauseMs !== this.speech.pauseMs()) this.speech.setPauseMs(pauseMs);
    if (talkMode === false && this.speech.talkMode()) void this.speech.switchTalkMode(false);
    if (bargeIn === false && this.speech.bargeIn()) void this.speech.switchBargeIn(false);
    this.waiting = { talkMode: talkMode ?? this.waiting.talkMode, bargeIn: bargeIn ?? this.waiting.bargeIn };
    void this.switchOn();
    this.revision.changed();
  }

  private async switchOn(): Promise<void> {
    const waiting = this.waiting;
    if (this.document.visibilityState === 'hidden') return;
    const talkMode = waiting.talkMode === true && !this.speech.talkMode();
    const bargeIn = waiting.bargeIn === true && !this.speech.bargeIn();
    if (!talkMode && !bargeIn) return;
    if (!(await this.microphone.microphoneGranted()) || this.waiting !== waiting) return;
    this.waiting = {};
    if (talkMode) await this.speech.switchTalkMode(true);
    if (bargeIn) await this.speech.switchBargeIn(true);
  }
}
