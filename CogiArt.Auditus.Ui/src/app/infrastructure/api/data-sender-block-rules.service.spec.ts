// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SenderBlockRule } from '../../domain/models/sender-block/sender-block-rule.interface';
import { SenderBlockSaved } from '../../domain/models/sender-block/sender-block-saved.interface';
import { auditusRequestInterceptor } from '../http/auditus-request.interceptor';
import { DataSenderBlockRulesService } from './data-sender-block-rules.service';

const URL = '/api/sender-block-rules';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const RULE: SenderBlockRule = {
  id: ID,
  channel: 'Mail',
  scope: 'Address',
  sender: 'jobs-noreply@linkedin.com',
  subjectPhrase: null,
  hitCount: 0,
  lastHitUtc: null,
  createdUtc: '2026-12-10T08:00:00Z',
};
const ADD_BODY = { messageRefId: 'ref-1', subjectPhrase: 'Stellenangebot', wholeDomain: false };
const OWNER_BODY = { sender: 'jobs@example.org', subjectPhrase: null, wholeDomain: true };
const SAVED: SenderBlockSaved = { rule: RULE, mergedCount: 2 };

describe('DataSenderBlockRulesService', () => {
  let api: DataSenderBlockRulesService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([auditusRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataSenderBlockRulesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the rules with a GET', () => {
    let rules: readonly SenderBlockRule[] | null = null;
    api.list().subscribe((value) => (rules = value));

    const request = http.expectOne(URL);
    request.flush([RULE]);

    expect(request.request.method).toBe('GET');
    expect(rules).toEqual([RULE]);
  });

  it('makes a rule with a POST of the JSON body and the guard header, and gives the stored rule back', () => {
    let stored: SenderBlockSaved | null = null;
    api.add(ADD_BODY).subscribe((value) => (stored = value));

    const request = http.expectOne(URL);
    request.flush(SAVED, { status: 201, statusText: 'Created' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(ADD_BODY);
    expect(request.request.headers.get('X-Auditus-Request')).toBe('1');
    expect(stored).toEqual(SAVED);
  });

  it('makes a rule from a typed-in sender with a POST to the by-sender route and the guard header', () => {
    let stored: SenderBlockSaved | null = null;
    api.addBySender(OWNER_BODY).subscribe((value) => (stored = value));

    const request = http.expectOne(`${URL}/by-sender`);
    request.flush(SAVED, { status: 201, statusText: 'Created' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(OWNER_BODY);
    expect(request.request.headers.get('X-Auditus-Request')).toBe('1');
    expect(stored).toEqual(SAVED);
  });

  it('changes the word in the subject with a PUT to the id and the guard header', () => {
    let done = false;
    api.update(ID, { subjectPhrase: null }).subscribe(() => (done = true));

    const request = http.expectOne(`${URL}/${ID}`);
    request.flush({ rule: null, mergedCount: 0 }, { status: 200, statusText: 'OK' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ subjectPhrase: null });
    expect(request.request.headers.get('X-Auditus-Request')).toBe('1');
    expect(done).toBe(true);
  });

  it('deletes a rule with a DELETE to the id and the guard header', () => {
    let done = false;
    api.remove(ID).subscribe(() => (done = true));

    const request = http.expectOne(`${URL}/${ID}`);
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    expect(request.request.headers.get('X-Auditus-Request')).toBe('1');
    expect(done).toBe(true);
  });

  it('sends a write once: a refusal is not repeated', () => {
    let failed = false;
    api.add(ADD_BODY).subscribe({ error: () => (failed = true) });

    http.expectOne(URL).flush(null, { status: 409, statusText: 'Conflict' });

    expect(failed).toBe(true);
    http.expectNone(URL);
  });
});
