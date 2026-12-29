// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AssistantRetentionService } from './assistant-retention.service';

const RETENTION_URL = '/api/assistant/history/retention';

describe('AssistantRetentionService', () => {
  let service: AssistantRetentionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(AssistantRetentionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it.each([30, null])('passes on the days the API answers: %s', (days) => {
    let answer: number | null | undefined;
    service.keptDays().subscribe((value) => (answer = value));

    http.expectOne({ method: 'GET', url: RETENTION_URL }).flush({ days });

    expect(answer).toBe(days);
  });

  it('answers null when the API cannot be asked', () => {
    let answer: number | null | undefined;
    service.keptDays().subscribe((value) => (answer = value));

    http.expectOne(RETENTION_URL).flush(null, { status: 500, statusText: 'Server Error' });

    expect(answer).toBeNull();
  });
});
