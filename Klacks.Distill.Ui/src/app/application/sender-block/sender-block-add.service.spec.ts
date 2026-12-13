// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { SenderBlockErrorKeys } from '../../domain/constants/sender-block-error-keys.constants';
import { SENDER_BLOCK_WRITE_OK } from '../../domain/helpers/sender-block-failure.helper';
import { SenderBlockAddService } from './sender-block-add.service';

const URL = '/api/sender-block-rules';
const BODY = { messageRefId: 'ref-1', subjectPhrase: null, wholeDomain: true };

describe('SenderBlockAddService', () => {
  let flow: SenderBlockAddService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), SenderBlockAddService] });
    flow = TestBed.inject(SenderBlockAddService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('makes the rule with one POST and reads nothing afterwards', async () => {
    const result = firstValueFrom(flow.add(BODY));

    const post = http.expectOne(URL);
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual(BODY);
    post.flush({ rule: { id: 'r-1' }, mergedCount: 0 }, { status: 201, statusText: 'Created' });

    expect(await result).toEqual(SENDER_BLOCK_WRITE_OK);
    http.expectNone(URL);
  });

  it('names the note that is gone for a 404', async () => {
    const result = firstValueFrom(flow.add(BODY));

    http.expectOne(URL).flush(null, { status: 404, statusText: 'Not Found' });

    expect((await result).errorKey).toBe(SenderBlockErrorKeys.NOTE_NOT_FOUND);
  });

  it('names a note that is no usable mail and a twin rule', async () => {
    const notMail = firstValueFrom(flow.add(BODY));
    http.expectOne(URL).flush({ errors: { MessageRefId: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    expect((await notMail).errorKey).toBe(SenderBlockErrorKeys.NOT_MAIL);

    const twin = firstValueFrom(flow.add(BODY));
    http.expectOne(URL).flush({ errors: { SubjectPhrase: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    expect((await twin).subjectErrorKey).toBe(SenderBlockErrorKeys.TWIN);
  });

  it('says how many narrower rules the new rule took over', async () => {
    const result = firstValueFrom(flow.add(BODY));

    http.expectOne(URL).flush({ rule: { id: 'r-1' }, mergedCount: 2 }, { status: 201, statusText: 'Created' });

    expect((await result).mergedCount).toBe(2);
  });

  it('names the covering rule when a broader rule already covers it', async () => {
    const result = firstValueFrom(flow.add(BODY));

    http.expectOne(URL).flush(
      { errors: { CoveredBy: ['x'] }, coveringRule: { scope: 'Address', sender: 'jobs@example.org', subjectPhrase: null } },
      { status: 400, statusText: 'Bad Request' },
    );

    const refused = await result;
    expect(refused.errorKey).toBe(SenderBlockErrorKeys.COVERED);
    expect(refused.coveringRule).toEqual({ scope: 'Address', sender: 'jobs@example.org', subjectPhrase: null });
  });

  it('names the full list for a 409', async () => {
    const result = firstValueFrom(flow.add(BODY));

    http.expectOne(URL).flush(null, { status: 409, statusText: 'Conflict' });

    expect((await result).errorKey).toBe(SenderBlockErrorKeys.LIMIT);
  });
});
