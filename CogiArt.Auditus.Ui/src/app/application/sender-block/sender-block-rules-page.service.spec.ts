// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { SenderBlockErrorKeys } from '../../domain/constants/sender-block-error-keys.constants';
import { UNREACHABLE_ERROR_KEY } from '../../domain/helpers/error-key.helper';
import { SENDER_BLOCK_WRITE_OK } from '../../domain/helpers/sender-block-failure.helper';
import { SenderBlockRule } from '../../domain/models/sender-block/sender-block-rule.interface';
import { SenderBlockRulesPageService } from './sender-block-rules-page.service';

const URL = '/api/sender-block-rules';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const RULE: SenderBlockRule = {
  id: ID,
  channel: 'Mail',
  scope: 'Address',
  sender: 'jobs-noreply@linkedin.com',
  subjectPhrase: 'Stellenangebot',
  hitCount: 3,
  lastHitUtc: '2026-12-09T07:00:00Z',
  createdUtc: '2026-12-01T08:00:00Z',
};
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const OK = SENDER_BLOCK_WRITE_OK;

describe('SenderBlockRulesPageService', () => {
  let page: SenderBlockRulesPageService;
  let http: HttpTestingController;

  const reads = (): number => http.match((request) => request.url === URL && request.method === 'GET').length;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), SenderBlockRulesPageService] });
    page = TestBed.inject(SenderBlockRulesPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('loads the rules', () => {
    page.load();
    expect(page.loading()).toBe(true);

    http.expectOne(URL).flush([RULE]);

    expect(page.loading()).toBe(false);
    expect(page.rules()).toEqual([RULE]);
    expect(page.errorKey()).toBeNull();
  });

  it('names a failed load', () => {
    page.load();

    http.expectOne(URL).error(new ProgressEvent('error'));

    expect(page.errorKey()).toBe(UNREACHABLE_ERROR_KEY);
    expect(page.rules()).toBeNull();
  });

  it('changes the word in the subject and reloads the list when it worked', async () => {
    const result = firstValueFrom(page.update(ID, { subjectPhrase: 'Job' }));

    const put = http.expectOne(`${URL}/${ID}`);
    expect(put.request.method).toBe('PUT');
    expect(put.request.body).toEqual({ subjectPhrase: 'Job' });
    put.flush({ rule: null, mergedCount: 0 }, { status: 200, statusText: 'OK' });

    expect(await result).toEqual(OK);
    expect(reads()).toBe(1);
  });

  it('adds a typed-in rule, says how many narrower rules it took over and reloads the list', async () => {
    const request = { sender: 'example.org', subjectPhrase: null, wholeDomain: true };
    const result = firstValueFrom(page.addBySender(request));

    const post = http.expectOne(`${URL}/by-sender`);
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual(request);
    post.flush({ rule: RULE, mergedCount: 3 }, { status: 201, statusText: 'Created' });

    expect(await result).toEqual({ ...OK, mergedCount: 3 });
    expect(reads()).toBe(1);
  });

  it('names an invalid typed-in sender at its field and reloads nothing', async () => {
    const result = firstValueFrom(page.addBySender({ sender: 'x', subjectPhrase: null, wholeDomain: false }));

    http.expectOne(`${URL}/by-sender`).flush({ errors: { Sender: ['x'] } }, { status: 400, statusText: 'Bad Request' });

    expect(await result).toEqual({ ...OK, senderErrorKey: SenderBlockErrorKeys.SENDER_INVALID });
    expect(reads()).toBe(0);
  });

  it('deletes a rule and reloads the list when it worked', async () => {
    const result = firstValueFrom(page.remove(ID));

    const remove = http.expectOne(`${URL}/${ID}`);
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null, NO_CONTENT);

    expect(await result).toEqual(OK);
    expect(reads()).toBe(1);
  });

  it('names a twin rule at the field for a 400 and reloads nothing', async () => {
    const result = firstValueFrom(page.update(ID, { subjectPhrase: 'Job' }));

    http.expectOne(`${URL}/${ID}`).flush({ errors: { SubjectPhrase: ['x'] } }, { status: 400, statusText: 'Bad Request' });

    expect(await result).toEqual({ ...OK, subjectErrorKey: SenderBlockErrorKeys.TWIN });
    expect(reads()).toBe(0);
  });

  it('names the recovery-code session for a 403 and reloads nothing', async () => {
    const result = firstValueFrom(page.remove(ID));

    http.expectOne(`${URL}/${ID}`).flush(null, { status: 403, statusText: 'Forbidden' });

    expect((await result).errorKey).toBe(SenderBlockErrorKeys.RESTRICTED);
    expect(reads()).toBe(0);
  });

  it('names a vanished rule for a 404 and reloads the list', async () => {
    const result = firstValueFrom(page.remove(ID));

    http.expectOne(`${URL}/${ID}`).flush(null, { status: 404, statusText: 'Not Found' });

    expect((await result).errorKey).toBe(SenderBlockErrorKeys.RULE_NOT_FOUND);
    expect(reads()).toBe(1);
  });

  it('reports a session that ended without a text', async () => {
    const result = firstValueFrom(page.update(ID, { subjectPhrase: null }));

    http.expectOne(`${URL}/${ID}`).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(await result).toEqual({ ...OK, sessionEnded: true });
  });
});
