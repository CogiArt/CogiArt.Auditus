// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DestroyRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { SessionService } from '../session/session.service';
import { UnsavedInputService } from './unsaved-input.service';

describe('UnsavedInputService', () => {
  const destroyRef = () => {
    const ends: (() => void)[] = [];
    const ref = { onDestroy: (end: () => void) => ends.push(end) } as unknown as DestroyRef;
    return { ref, destroy: () => ends.forEach((end) => end()) };
  };

  const create = (): UnsavedInputService => {
    TestBed.configureTestingModule({ providers: [provideHttpClient()] });
    TestBed.inject(SessionService).state.set('SignedIn');
    return TestBed.inject(UnsavedInputService);
  };

  it('holds nothing at first', () => {
    expect(create().hasUnsaved()).toBe(false);
  });

  it('holds input while one of the watched parts says so', () => {
    const service = create();
    let shown = false;
    service.watch(() => shown, destroyRef().ref);
    service.watch(() => false, destroyRef().ref);

    expect(service.hasUnsaved()).toBe(false);
    shown = true;
    expect(service.hasUnsaved()).toBe(true);
  });

  it('forgets a part that ended', () => {
    const service = create();
    const part = destroyRef();
    service.watch(() => true, part.ref);

    part.destroy();

    expect(service.hasUnsaved()).toBe(false);
  });

  it('holds nothing once the session has ended, so the way to the sign-in page is never asked about', () => {
    const service = create();
    service.watch(() => true, destroyRef().ref);

    TestBed.inject(SessionService).state.set('SignedOut');

    expect(service.hasUnsaved()).toBe(false);
  });
});
