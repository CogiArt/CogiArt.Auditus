// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { createEnvironmentInjector, EnvironmentInjector, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { LanguageService } from '@cogiart/common/language';
import { MicrophoneAccessService } from '@cogiart/common/speech/media/microphone-access.service';
import { SpeechInputPreferencesService } from '@cogiart/common/speech/settings/speech-input-preferences.service';
import { SpeechSettingsRevisionService } from '@cogiart/common/speech/settings/speech-settings-revision.service';
import { ThemeService } from '@cogiart/common/theme';
import { TranslateModule } from '@ngx-translate/core';
import { SessionState } from '../../domain/models/session/session-state.type';
import { AssistantBridgeChannel } from '../../infrastructure/broadcast/assistant-bridge.channel';
import { BROADCAST_PORT_FACTORY } from '../../infrastructure/broadcast/broadcast-port-factory.token';
import { FakeBroadcast } from '../../testing/fake-broadcast.testing';
import { SessionService } from '../session/session.service';
import { SettingsAnnouncerService } from './settings-announcer.service';
import { SettingsFollowerService } from './settings-follower.service';
import { ShellWindowService } from './shell-window.service';

describe('the settings of the text window in the other windows', () => {
  let bus: FakeBroadcast;
  let granted: boolean;
  let probe: ReturnType<typeof vi.fn>;
  let session: ReturnType<typeof signal<SessionState | null>>;
  let load: ReturnType<typeof vi.fn>;
  let text: EnvironmentInjector;
  let bar: EnvironmentInjector;

  const settled = async (): Promise<void> => {
    TestBed.tick();
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  };

  const openWindow = (hosted: boolean, usesMirror: boolean): EnvironmentInjector =>
    createEnvironmentInjector(
      [
        AssistantBridgeChannel,
        ThemeService,
        LanguageService,
        SpeechSettingsRevisionService,
        SpeechInputPreferencesService,
        SettingsAnnouncerService,
        SettingsFollowerService,
        { provide: MicrophoneAccessService, useValue: { microphoneGranted: async () => granted, probe } },
        { provide: ShellWindowService, useValue: { hosted, usesMirror } },
      ],
      TestBed.inject(EnvironmentInjector),
    );

  const open = async (hosted = true): Promise<void> => {
    bar = openWindow(hosted, false);
    text = openWindow(hosted, true);
    bar.get(SettingsFollowerService).start();
    text.get(SettingsAnnouncerService).start();
    await settled();
  };

  const announced = (): number => bus.posted.filter((message) => (message as { type: string }).type === 'settings-changed').length;

  beforeEach(() => {
    localStorage.clear();
    bus = new FakeBroadcast();
    granted = true;
    probe = vi.fn().mockResolvedValue('ok');
    session = signal<SessionState | null>(null);
    load = vi.fn();
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        { provide: BROADCAST_PORT_FACTORY, useValue: bus.open },
        { provide: SessionService, useValue: { state: session } },
        { provide: PreferenceSyncService, useValue: { load } },
      ],
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
  });

  it('takes the theme and language the server keeps once the bar is signed in, at every sign-in', async () => {
    await open();
    expect(load).not.toHaveBeenCalled();

    session.set('SignedIn');
    await settled();
    expect(load).toHaveBeenCalledOnce();

    session.set('SignedOut');
    await settled();
    session.set('SignedIn');
    await settled();
    expect(load).toHaveBeenCalledTimes(2);
  });

  it('asks the server for nothing outside a shell window', async () => {
    await open(false);
    session.set('SignedIn');
    await settled();

    expect(load).not.toHaveBeenCalled();
  });

  it('says nothing when the window opens', async () => {
    await open();

    expect(announced()).toBe(0);
  });

  it('applies theme, language and speech presets chosen in the text window, once and without an echo', async () => {
    await open();
    const revision = bar.get(SpeechSettingsRevisionService).revision();
    const theme = bar.get(ThemeService).theme() === 'dark' ? 'light' : 'dark';

    text.get(ThemeService).setTheme(theme);
    text.get(LanguageService).setLanguage('de');
    text.get(SpeechInputPreferencesService).setPauseMs(2500);
    await settled();

    expect(bar.get(ThemeService).theme()).toBe(theme);
    expect(bar.get(LanguageService).language()).toBe('de');
    expect(bar.get(SpeechInputPreferencesService).pauseMs()).toBe(2500);
    expect(bar.get(SpeechSettingsRevisionService).revision()).toBeGreaterThan(revision);
    expect(announced()).toBe(1);
  });

  it('switches talk mode and interruption on only while the microphone is already allowed', async () => {
    await open();
    const presets = bar.get(SpeechInputPreferencesService);
    granted = false;

    await text.get(SpeechInputPreferencesService).switchTalkMode(true);
    await text.get(SpeechInputPreferencesService).switchBargeIn(true);
    probe.mockClear();
    await settled();

    expect(presets.talkMode()).toBe(false);
    expect(presets.bargeIn()).toBe(false);
    expect(probe).not.toHaveBeenCalled();
    expect(localStorage.getItem('auditus.talk-mode')).toBe('on');

    granted = true;
    window.dispatchEvent(new Event('focus'));
    await settled();

    expect(presets.talkMode()).toBe(true);
    expect(presets.bargeIn()).toBe(true);
  });

  it('carries only what changed, so a later theme change never undoes talk mode chosen in the bar', async () => {
    await open();
    await bar.get(SpeechInputPreferencesService).switchTalkMode(true);

    text.get(ThemeService).setTheme(text.get(ThemeService).theme() === 'dark' ? 'light' : 'dark');
    await settled();

    expect(bar.get(SpeechInputPreferencesService).talkMode()).toBe(true);
    expect(localStorage.getItem('auditus.talk-mode')).toBe('on');
  });

  it('switches off again what still waits to be switched on', async () => {
    await open();
    granted = false;
    await text.get(SpeechInputPreferencesService).switchTalkMode(true);
    await settled();
    await text.get(SpeechInputPreferencesService).switchTalkMode(false);
    await settled();

    granted = true;
    window.dispatchEvent(new Event('focus'));
    await settled();

    expect(bar.get(SpeechInputPreferencesService).talkMode()).toBe(false);
  });

  it('does nothing in a plain browser', async () => {
    await open(false);

    text.get(ThemeService).setTheme('dark');
    await settled();

    expect(bus.opened).toEqual([]);
  });
});
