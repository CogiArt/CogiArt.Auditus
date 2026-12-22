// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcAppLinkClientsCardComponent } from '@cogiart/common/app-link';
import libraryEnglish from '@cogiart/common/app-link/i18n/en.json';
import { mergeCatalogues, provideCogiArtCommon } from '@cogiart/common/core';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { of } from 'rxjs';
import auditusEnglish from '../../../../assets/i18n/en.json';
import { AUDITUS_COGIART_COMMON_CONFIG } from '../../../cogiart-common.config';
import { settle, textOf } from '../../../testing/dom.testing';
import { useEnglish } from '../../../testing/translation.testing';
import { freshSignInInterceptor } from '../../shared/step-up-dialog/fresh-sign-in.interceptor';
import { StepUpDialogService } from '../../shared/step-up-dialog/step-up-dialog.service';

const CLIENTS_URL = '/api/app-link/clients';
const CODES_URL = '/api/app-link/codes';
const STALE = { status: 403, statusText: 'Forbidden', headers: { 'X-Auditus-Fresh-Sign-In': 'required' } };
const CODE = 'cogiart-link1.address.secret';
const EMPTY_LIST = { locked: false, linked: false, clients: [] };
const MERGED_ENGLISH = mergeCatalogues([libraryEnglish], auditusEnglish, 'Auditus');

describe('the connected apps card inside Auditus', () => {
  let fixture: ComponentFixture<KcAppLinkClientsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let confirm: ReturnType<typeof vi.fn>;

  const create = async (confirmed: boolean): Promise<void> => {
    confirm = vi.fn(() => of(confirmed));
    TestBed.configureTestingModule({
      imports: [KcAppLinkClientsCardComponent],
      providers: [
        provideHttpClient(withInterceptors([freshSignInInterceptor])),
        provideHttpClientTesting(),
        provideCogiArtCommon(AUDITUS_COGIART_COMMON_CONFIG),
        { provide: StepUpDialogService, useValue: { confirm } },
        importProvidersFrom(
          TranslateModule.forRoot({ loader: { provide: TranslateLoader, useValue: { getTranslation: () => of(MERGED_ENGLISH) } } }),
        ),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcAppLinkClientsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(EMPTY_LIST);
    await settle(fixture);
  };

  const press = async (): Promise<void> => {
    host.querySelector<HTMLButtonElement>('#kc-app-link-create')?.click();
    await settle(fixture);
    http.expectOne({ method: 'POST', url: CODES_URL }).flush(null, STALE);
    await settle(fixture);
  };

  afterEach(() => {
    try {
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('asks for the step-up of Auditus on a stale sign-in, repeats once and shows the code, without any sign-in route of the library', async () => {
    await create(true);
    await press();

    http.expectOne({ method: 'POST', url: CODES_URL }).flush({ id: '1', code: CODE, expiresUtc: '2030-01-01T00:00:00Z' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush({ ...EMPTY_LIST, clients: [{ id: '1', label: '', state: 'Waiting', createdUtc: '2030-01-01T00:00:00Z', revocationDeliverable: true }] });
    await settle(fixture);

    expect(confirm).toHaveBeenCalledTimes(1);
    expect(host.querySelector<HTMLInputElement>('#kc-app-link-code')?.value).toBe(CODE);
    expect(textOf(host)).toContain('Connected apps');
  });

  it('creates nothing and offers no library step-up form when the step-up is cancelled', async () => {
    await create(false);
    await press();
    http.expectOne(CLIENTS_URL).flush(EMPTY_LIST);
    await settle(fixture);

    expect(host.querySelector('#kc-app-link-code')).toBeNull();
    expect(host.querySelector('kc-step-up-form')).toBeNull();
  });
});
