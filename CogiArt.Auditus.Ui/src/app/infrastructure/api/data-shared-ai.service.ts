// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the AI from the shared settings: the stored choice (no other app is asked), a look at what is offered (never a key),
 * taking one model over and going back to the own providers. Nothing is repeated.
 * @param request - Provider, address and model exactly as they were shown and confirmed
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { SharedAiOffer } from '../../domain/models/llm/shared-ai-offer.interface';
import { SharedAiStatus } from '../../domain/models/llm/shared-ai-status.interface';
import { SharedAiUseRequest } from '../../domain/models/llm/shared-ai-use-request.interface';

@Injectable({ providedIn: 'root' })
export class DataSharedAiService {
  private readonly http = inject(HttpClient);

  status(): Observable<SharedAiStatus> {
    return this.http.get<SharedAiStatus>(ApiRoutes.LLM_SHARED);
  }

  offer(): Observable<SharedAiOffer> {
    return this.http.post<SharedAiOffer>(ApiRoutes.LLM_SHARED_OFFER, null);
  }

  use(request: SharedAiUseRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.LLM_SHARED_CHOICE, request);
  }

  useOwn(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.LLM_SHARED_CHOICE);
  }
}
