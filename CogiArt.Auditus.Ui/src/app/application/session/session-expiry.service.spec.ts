// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SessionExpiryService } from './session-expiry.service';
import { SessionService } from './session.service';

describe('SessionExpiryService', () => {
  const end = (url: string) => {
    const navigate = vi.fn(async () => true);
    const markSignedOut = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        { provide: Router, useValue: { url, navigate, currentNavigation: () => null } },
        { provide: NgbModal, useValue: { dismissAll: vi.fn() } },
        { provide: SessionService, useValue: { state: () => 'SignedIn', markSignedOut } },
      ],
    });
    TestBed.inject(SessionExpiryService).end();
    return { navigate, markSignedOut };
  };

  it.each(['/bar', '/panel', '/panel?x=1'])('marks the session ended on %s without leaving the page', (url) => {
    const { navigate, markSignedOut } = end(url);

    expect(markSignedOut).toHaveBeenCalledOnce();
    expect(navigate).not.toHaveBeenCalled();
  });

  it.each(['/from-house', '/from-house#start.abc'])('stays on the return page of the sign-in at another app (%s)', (url) => {
    const { navigate } = end(url);

    expect(navigate).not.toHaveBeenCalled();
  });

  it('opens the sign-in page from a page of the frame', () => {
    const { navigate } = end('/notes');

    expect(navigate).toHaveBeenCalledOnce();
  });
});
