// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot } from '@angular/router';
import { KcUnsavedInputService } from '@cogiart/common/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { SessionService } from '../session/session.service';
import { reportShellInput } from './report-shell-input.helper';
import { auditusUnsavedInputGuard } from './unsaved-input.guard';

describe('auditusUnsavedInputGuard', () => {
  const route = {} as ActivatedRouteSnapshot;
  const url = {} as RouterStateSnapshot;

  const leave = (state: 'SignedIn' | 'SignedOut', holds: boolean) => {
    TestBed.configureTestingModule({ imports: [TranslateModule.forRoot()], providers: [provideHttpClient()] });
    TestBed.inject(SessionService).state.set(state);
    TestBed.inject(KcUnsavedInputService).register({ once: () => holds });
    return TestBed.runInInjectionContext(() => auditusUnsavedInputGuard({}, route, url, url));
  };

  const asked = (): boolean => TestBed.inject(NgbModal).hasOpenModals();

  afterEach(() => TestBed.inject(NgbModal).dismissAll());

  it('asks before a value shown once is left behind', () => {
    expect(leave('SignedIn', true)).not.toBe(true);
    expect(asked()).toBe(true);
  });

  it('lets the page go when nothing is held', () => {
    expect(leave('SignedIn', false)).toBe(true);
    expect(asked()).toBe(false);
  });

  it('does not ask for what the shell holds beside the page, which counts again afterwards', () => {
    TestBed.configureTestingModule({ imports: [TranslateModule.forRoot()], providers: [provideHttpClient()] });
    TestBed.inject(SessionService).state.set('SignedIn');
    TestBed.runInInjectionContext(() => reportShellInput(() => true));

    expect(TestBed.runInInjectionContext(() => auditusUnsavedInputGuard({}, route, url, url))).toBe(true);
    expect(asked()).toBe(false);
    expect(TestBed.inject(KcUnsavedInputService).hasUnsavedInput()).toBe(true);
  });

  it('never asks once the session has ended', () => {
    expect(leave('SignedOut', true)).toBe(true);
    expect(asked()).toBe(false);
  });
});
