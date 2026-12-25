// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SessionService } from '../../../../application/session/session.service';
import { KcUnsavedInputService } from '@cogiart/common/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import libraryEnglish from '@cogiart/common/app-link/i18n/en.json';
import { mergeCatalogues, provideCogiArtCommon } from '@cogiart/common/core';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { of } from 'rxjs';
import auditusEnglish from '../../../../../assets/i18n/en.json';
import { AUDITUS_COGIART_COMMON_CONFIG } from '../../../../cogiart-common.config';
import { settle, textOf } from '../../../../testing/dom.testing';
import { useEnglish } from '../../../../testing/translation.testing';
import { ConnectedAppsComponent } from './connected-apps.component';

const CLIENTS_URL = '/api/app-link/clients';
const CODES_URL = '/api/app-link/codes';
const SETTINGS_URL = '/api/owner-notifications/settings';
const EMPTY_LIST = { locked: false, linked: false, clients: [] };
const HINT = 'No security alert reaches you';
const MERGED_ENGLISH = mergeCatalogues([libraryEnglish], auditusEnglish, 'Auditus');

describe('ConnectedAppsComponent', () => {
  let fixture: ComponentFixture<ConnectedAppsComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [ConnectedAppsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideCogiArtCommon(AUDITUS_COGIART_COMMON_CONFIG),
        importProvidersFrom(
          TranslateModule.forRoot({ loader: { provide: TranslateLoader, useValue: { getTranslation: () => of(MERGED_ENGLISH) } } }),
        ),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ConnectedAppsComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(EMPTY_LIST);
    await settle(fixture);
  });

  afterEach(() => {
    try {
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  const createCode = async (securityAlertsReach: boolean): Promise<void> => {
    host.querySelector<HTMLButtonElement>('#kc-app-link-create')?.click();
    await settle(fixture);
    http.expectOne(SETTINGS_URL).flush({ securityAlertsReach });
    http.expectOne({ method: 'POST', url: CODES_URL }).flush({ id: '1', code: 'code', expiresUtc: '2030-01-01T00:00:00Z' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush({
      ...EMPTY_LIST,
      clients: [{ id: '1', label: '', state: 'Waiting', createdUtc: '2030-01-01T00:00:00Z', revocationDeliverable: true }],
    });
    await settle(fixture);
  };

  it('counts a shown connect code as unsaved input, until it is hidden', async () => {
    TestBed.inject(SessionService).state.set('SignedIn');
    expect(TestBed.inject(KcUnsavedInputService).hasUnsavedInput()).toBe(false);

    await createCode(true);
    expect(TestBed.inject(KcUnsavedInputService).hasUnsavedInput()).toBe(true);

    host.querySelector<HTMLButtonElement>('#kc-app-link-dismiss')?.click();
    await settle(fixture);
    expect(TestBed.inject(KcUnsavedInputService).hasUnsavedInput()).toBe(false);
  });

  it('says where link codes are made once the sign-in was handed over to another app', async () => {
    expect(textOf(host)).not.toContain('app that handles your sign-in');

    TestBed.inject(SessionService).signInAtHouse.set(true);
    await settle(fixture);

    expect(textOf(host)).toContain('New link codes are created in the app that handles your sign-in.');
  });

  it('says nothing and reads no notification settings before a code is asked for', () => {
    expect(textOf(host)).not.toContain(HINT);
  });

  it('warns with a link to the notification settings when no alert reaches the owner', async () => {
    await createCode(false);

    expect(textOf(host)).toContain(HINT);
    expect(textOf(host)).toContain('Set up notifications');
    expect(host.querySelector('p.alert a')?.getAttribute('href')).toBe('/settings#notifications');
  });

  it('says nothing when an alert reaches the owner', async () => {
    await createCode(true);

    expect(textOf(host)).not.toContain(HINT);
  });
});
