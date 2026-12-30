// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KcHouseNavService } from '@cogiart/common/frame';
import { provideRouter } from '@angular/router';
import { SessionService } from '../../../../application/session/session.service';
import { PreferenceStorageService } from '../../../../infrastructure/storage/preference-storage.service';
import { textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ProfileHomeComponent } from './profile-home.component';


describe('ProfileHomeComponent', () => {
  afterEach(() => TestBed.resetTestingModule());

  const create = (passkeysEnabled = false): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [ProfileHomeComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } }],
    });
    useEnglish();
    TestBed.inject(SessionService).passkeysEnabled.set(passkeysEnabled);
    const fixture = TestBed.createComponent(ProfileHomeComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  const tagsOf = (row: Element | null): string[] => Array.from(row?.children ?? []).map((tile) => tile.tagName.toLowerCase());

  const sectionTitles = (host: HTMLElement): string[] => Array.from(host.querySelectorAll('kc-section-header h2')).map((heading) => textOf(heading));

  it('is laid out as the shared sections: what belongs to the account for all apps, then the section of Auditus', () => {
    const host = create();

    expect(textOf(host.querySelector('h1#profile-home-headline.container-headline'))).toBe('Profile');
    expect(sectionTitles(host)).toEqual(['General', 'Auditus']);
    const all = host.querySelector('#kc-section-all');
    expect(tagsOf(all?.querySelector('#profile-home-row') ?? null)).toEqual(['kc-appearance-card', 'app-profile-picture']);
    expect(all?.querySelector('#profile-home-security-row')).toBeNull();
    expect(tagsOf(host.querySelector('#kc-section-listen #profile-home-security-row'))).toEqual([
      'app-profile-password',
      'app-profile-second-factor',
      'app-profile-devices',
      'app-profile-pending-changes',
      'app-profile-sign-ins',
      'app-profile-changes',
    ]);
    expect(host.querySelector('.container-dashboard > .bottom-border-space')).not.toBeNull();
  });

  it('moves the picture to the sign-in cards inside a house, where the section for all apps is not shown', () => {
    const host = create();

    TestBed.inject(KcHouseNavService).shared.set(true);
    TestBed.tick();

    expect(host.querySelector('#kc-section-all')).toBeNull();
    expect(host.querySelectorAll('app-profile-picture').length).toBe(1);
    expect(host.querySelector('#kc-section-listen #profile-home-security-row app-profile-picture')).not.toBeNull();
  });

  it('keeps the heading "Sign-in and security" above the cards of the sign-in, one level below the section', () => {
    const host = create();

    const heading = host.querySelector('#profile-home-security-heading');
    expect(heading?.tagName).toBe('H3');
    expect(textOf(heading)).toBe('Sign-in and security');
    expect(heading?.querySelector('button')).toBeNull();
    expect(host.querySelector('section[aria-labelledby="profile-home-security-heading"] #profile-home-security-row')).not.toBeNull();
  });

  it('puts the passkeys between the second factor and the devices only when the API offers them', () => {
    const host = create(true);

    expect(tagsOf(host.querySelector('#profile-home-security-row'))).toEqual([
      'app-profile-password',
      'app-profile-second-factor',
      'app-profile-passkeys',
      'app-profile-devices',
      'app-profile-pending-changes',
      'app-profile-sign-ins',
      'app-profile-changes',
    ]);
  });

  it('no longer shows the test of the microphone: it is a card of the section "Speech" of the settings', () => {
    const host = create(true);

    expect(host.querySelector('app-profile-microphone-test, app-speech-microphone-test-card, kc-speech-microphone-test-card, #profile-microphone-test')).toBeNull();
    expect(Array.from(host.querySelectorAll('.profile-home-row > *')).length).toBe(9);
  });
});
