// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address of one note. It shows nothing itself: it goes to the notes page in the tab "All" without any filter or search, the
 * only selection that holds every note, and once there asks for the card of the note, as a jump from the briefing does. The
 * request is made only when the notes page is where that navigation ended, so none is left waiting for a later visit. It takes this address's place
 * in the history.
 */
import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { NoteFocusRequestService } from '../../../../application/notes/note-focus-request.service';
import { AppPaths } from '../../../../domain/constants/app-paths.constants';
import { NOTE_FILTER_QUERY } from '../../../../domain/constants/note-filter.constants';
import { NOTE_LINK_ID_PARAMETER, NOTE_LINK_NOT_FOUND_KEY } from '../../../../domain/constants/note-link.constants';
import { NOTE_STATE_ALL } from '../../../../domain/constants/note-state.constants';

@Component({ selector: 'app-note-link', template: '', changeDetection: ChangeDetectionStrategy.OnPush })
export class NoteLinkComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly focusRequest = inject(NoteFocusRequestService);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get(NOTE_LINK_ID_PARAMETER);
    if (id === null) return;
    void this.router
      .navigate(['/', AppPaths.NOTES], { queryParams: { [NOTE_FILTER_QUERY.state]: NOTE_STATE_ALL }, replaceUrl: true })
      .then((navigated) => {
        if (navigated && this.router.url.startsWith(`/${AppPaths.NOTES}?`)) this.focusRequest.request(id, NOTE_LINK_NOT_FOUND_KEY);
      });
  }
}
