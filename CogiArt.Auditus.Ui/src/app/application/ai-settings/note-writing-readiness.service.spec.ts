// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { modelOf, providerOf } from '../../testing/ai-settings.testing';
import { NoteWritingReadinessService } from './note-writing-readiness.service';

describe('NoteWritingReadinessService with a model of the common settings', () => {
  let service: NoteWritingReadinessService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), NoteWritingReadinessService] });
    service = TestBed.inject(NoteWritingReadinessService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const answer = (models: object[]): void => {
    service.check();
    http.expectOne('/api/llm/providers').flush([providerOf()]);
    http.expectOne('/api/llm/models').flush(models);
  };

  const shared = (pause: string | null): void => {
    const choice = pause === null ? null : { providerId: 'p1', modelId: 'm', pause };
    http.expectOne('/api/llm/shared').flush({ paired: true, locked: false, connectedApps: false, choice });
  };

  it('is ready with an own default model when nothing of the common settings is chosen', () => {
    answer([modelOf({ isDefault: true })]);
    shared(null);

    expect(service.ready()).toBe(true);
  });

  it('is not ready while the choice is paused, also with an own default model', () => {
    answer([modelOf({ isDefault: true })]);
    shared('Unconfirmed');

    expect(service.ready()).toBe(false);
  });

  it('keeps the warning when nothing of the common settings is chosen', () => {
    answer([]);
    shared(null);

    expect(service.problem()).not.toBeNull();
    expect(service.ready()).toBe(false);
  });

  it('is ready with a chosen model although there is no own default', () => {
    answer([]);
    shared('None');

    expect(service.problem()).toBeNull();
    expect(service.ready()).toBe(true);
  });

  it('is neither ready nor warns about the own model while the choice is paused', () => {
    answer([]);
    shared('Revoked');

    expect(service.problem()).toBeNull();
    expect(service.ready()).toBe(false);
  });

  it('keeps the warning when the choice cannot be read', () => {
    answer([]);
    http.expectOne('/api/llm/shared').flush(null, { status: 500, statusText: 'Server Error' });

    expect(service.problem()).not.toBeNull();
    expect(service.ready()).toBe(false);
  });

  it('is not ready with an own default model while the choice cannot be read', () => {
    answer([modelOf({ isDefault: true })]);
    http.expectOne('/api/llm/shared').flush(null, { status: 500, statusText: 'Server Error' });

    expect(service.problem()).toBeNull();
    expect(service.ready()).toBe(false);
  });
});
