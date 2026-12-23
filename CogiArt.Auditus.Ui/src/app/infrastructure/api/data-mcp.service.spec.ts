// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { auditusRequestInterceptor } from '../http/auditus-request.interceptor';
import { DataMcpService } from './data-mcp.service';

const ACCESS_URL = '/api/mcp-access';

describe('DataMcpService', () => {
  let api: DataMcpService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([auditusRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataMcpService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the switch with a GET on its own route, outside the token routes of the library', () => {
    api.settings().subscribe();

    const settings = http.expectOne(ACCESS_URL);
    expect(settings.request.method).toBe('GET');
    settings.flush({ enabled: false, allowedByConfiguration: true, internetMode: false, sameMachineOnly: false });
  });

  it('sets the switch with a PUT of {enabled} and the guard header', () => {
    api.updateSettings(true).subscribe();

    const request = http.expectOne(ACCESS_URL);
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ enabled: true });
    expect(request.request.headers.get('X-Auditus-Request')).toBe('1');
  });
});
