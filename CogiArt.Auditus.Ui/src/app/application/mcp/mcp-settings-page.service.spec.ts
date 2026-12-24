// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { mcpSettingsOf } from '../../testing/mcp.testing';
import { WriteResult } from '../shared/write-result.interface';
import { McpSettingsPageService } from './mcp-settings-page.service';

const SETTINGS_URL = '/api/mcp-access';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('McpSettingsPageService', () => {
  let http: HttpTestingController;
  let service: McpSettingsPageService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), McpSettingsPageService] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(McpSettingsPageService);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  it('loads the switch only (the tokens belong to the library card) and keeps the last good value when a later load fails', () => {
    service.load();
    expect(service.settingsLoading()).toBe(true);
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(mcpSettingsOf({ enabled: true }));

    expect(service.settings()).toEqual({ enabled: true, allowedByConfiguration: true, internetMode: false, sameMachineOnly: false });
    expect(service.settingsErrorKey()).toBeNull();
    http.expectNone({ method: 'GET', url: '/api/mcp/tokens' });

    service.load();
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(null, { status: 500, statusText: 'Server Error' });
    expect(service.settingsErrorKey()).toBe('errors.generic');
    expect(service.settings()?.enabled).toBe(true);
  });

  it('gives no error text for a 401 on a load: the session interceptor opens the sign-in page', () => {
    service.load();
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(service.settingsErrorKey()).toBeNull();
  });

  it('sets the switch with a PUT and reloads the switch', () => {
    let result: WriteResult | null = null;

    service.setEnabled(true).subscribe((value) => (result = value));
    const put = http.expectOne({ method: 'PUT', url: SETTINGS_URL });
    expect(put.request.body).toEqual({ enabled: true });
    put.flush(null, NO_CONTENT);

    expect(result).toEqual({ errorKey: null, sessionEnded: false });
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(mcpSettingsOf({ enabled: true }));
    expect(service.settings()?.enabled).toBe(true);
  });

  it('answers a refused switch (409 DisabledByConfiguration) with its key and reloads nothing', () => {
    let result: WriteResult | null = null;

    service.setEnabled(true).subscribe((value) => (result = value));
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush({ result: 'DisabledByConfiguration' }, { status: 409, statusText: 'Conflict' });

    expect(result).toEqual({ errorKey: 'mcp.error.disabled-by-configuration', sessionEnded: false });
    http.expectNone({ method: 'GET', url: SETTINGS_URL });
  });

  it('tells that the session ended on a 401 of a write', () => {
    let result: WriteResult | null = null;

    service.setEnabled(false).subscribe((value) => (result = value));
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(result).toEqual({ errorKey: null, sessionEnded: true });
  });
});
