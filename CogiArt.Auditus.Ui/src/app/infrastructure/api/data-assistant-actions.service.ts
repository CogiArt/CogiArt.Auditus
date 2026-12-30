// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the owner's side of the assistant's actions: confirm the open card (the answer is the card as it ended, or null when it
 * has the wrong shape), cancel it, and undo an executed action by its audit entry; and the read of the action log, newest first (an
 * answer that is no list is an error). None of them involves a model.
 * @param pendingId - The id of the open card
 * @param logId - The id of the audit entry to undo
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { actionCardOf } from '../../domain/helpers/assistant-action.helper';
import { AssistantActionCard } from '../../domain/models/assistant/assistant-action-card.interface';
import { AssistantActionLogItem } from '../../domain/models/assistant/assistant-action-log-item.interface';

const CONFIRM_SEGMENT = '/confirm';
const LOG_SEGMENT = '/log/';
const UNDO_SEGMENT = '/undo';
const PATH_SEPARATOR = '/';
const NO_LIST_MESSAGE = 'The action log answer is not a list.';

const logItemsOf = (answer: unknown): readonly AssistantActionLogItem[] => {
  if (!Array.isArray(answer)) throw new Error(NO_LIST_MESSAGE);
  return answer.filter((item): item is AssistantActionLogItem => typeof item === 'object' && item !== null);
};

@Injectable({ providedIn: 'root' })
export class DataAssistantActionsService {
  private readonly http = inject(HttpClient);

  log(): Observable<readonly AssistantActionLogItem[]> {
    return this.http.get<unknown>(ApiRoutes.ASSISTANT_ACTIONS).pipe(map(logItemsOf));
  }

  confirm(pendingId: string): Observable<AssistantActionCard | null> {
    const route = ApiRoutes.ASSISTANT_ACTIONS + PATH_SEPARATOR + encodeURIComponent(pendingId) + CONFIRM_SEGMENT;
    return this.http.post<unknown>(route, null).pipe(map((answer) => actionCardOf(answer, null)));
  }

  cancel(pendingId: string): Observable<void> {
    return this.http.delete<void>(ApiRoutes.ASSISTANT_ACTIONS + PATH_SEPARATOR + encodeURIComponent(pendingId));
  }

  undo(logId: string): Observable<AssistantActionCard | null> {
    const route = ApiRoutes.ASSISTANT_ACTIONS + LOG_SEGMENT + encodeURIComponent(logId) + UNDO_SEGMENT;
    return this.http.post<unknown>(route, null).pipe(map((answer) => actionCardOf(answer, null)));
  }
}
