// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the running thread of the assistant: read it (at most the newest 500 messages within the retention time, oldest
 * first, in plain text), ask how long a message is kept, and delete all of it.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { AssistantHistoryItem } from '../../domain/models/assistant/assistant-history-item.interface';
import { AssistantRetention } from '../../domain/models/assistant/assistant-retention.interface';

@Injectable({ providedIn: 'root' })
export class DataAssistantHistoryService {
  private readonly http = inject(HttpClient);

  list(): Observable<AssistantHistoryItem[]> {
    return this.http.get<AssistantHistoryItem[]>(ApiRoutes.ASSISTANT_HISTORY);
  }

  retention(): Observable<AssistantRetention> {
    return this.http.get<AssistantRetention>(ApiRoutes.ASSISTANT_HISTORY_RETENTION);
  }

  clear(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.ASSISTANT_HISTORY);
  }
}
