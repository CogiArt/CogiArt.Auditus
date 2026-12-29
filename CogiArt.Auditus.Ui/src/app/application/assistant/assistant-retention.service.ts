// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How long a message of the assistant's thread is kept. It stands apart from the turn service, so every window that shows the thread,
 * a mirror too, asks the server itself.
 */
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of } from 'rxjs';
import { DataAssistantHistoryService } from '../../infrastructure/api/data-assistant-history.service';

@Injectable({ providedIn: 'root' })
export class AssistantRetentionService {
  private readonly history = inject(DataAssistantHistoryService);

  /** The days, asked now; null when the API does not know or does not answer. */
  keptDays(): Observable<number | null> {
    return this.history.retention().pipe(
      map(({ days }) => days),
      catchError(() => of(null)),
    );
  }
}
