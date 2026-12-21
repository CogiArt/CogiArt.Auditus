// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { OwnerNotificationLanguageSyncService } from './owner-notification-language-sync.service';

const URL = '/api/owner-notifications/language';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('OwnerNotificationLanguageSyncService', () => {
  let service: OwnerNotificationLanguageSyncService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(OwnerNotificationLanguageSyncService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('writes the chosen language', () => {
    service.follow('fr');

    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body).toEqual({ language: 'fr' });
    request.flush(null, NO_CONTENT);
  });

  it('writes quick changes one after the other, so the last choice is the one that stays', () => {
    service.follow('fr');
    service.follow('it');

    const first = http.expectOne({ method: 'PUT', url: URL });
    expect(first.request.body).toEqual({ language: 'fr' });
    first.flush(null, NO_CONTENT);

    const second = http.expectOne({ method: 'PUT', url: URL });
    expect(second.request.body).toEqual({ language: 'it' });
    second.flush(null, NO_CONTENT);
  });

  it.each([
    [500, 'Server Error'],
    [401, 'Unauthorized'],
    [400, 'Bad Request'],
  ])('swallows a failure (%s) and still sends the next change', (status, statusText) => {
    service.follow('it');
    http.expectOne({ method: 'PUT', url: URL }).flush(null, { status, statusText });

    service.follow('de');

    const next = http.expectOne({ method: 'PUT', url: URL });
    expect(next.request.body).toEqual({ language: 'de' });
    next.flush(null, NO_CONTENT);
  });
});
