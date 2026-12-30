// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The choice between the own AI providers and a model of the shared settings: the stored state, read when somebody asks and shared by
 * the card and the warning about the default model, and the calls that look at the offer and switch. A failed read keeps nothing, so
 * nobody shows a stale choice.
 * @param status - The last answer; null before the first one and after a failed read
 * @param failed - The last read failed
 */
import { inject, Injectable, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { SharedAiOffer } from '../../domain/models/llm/shared-ai-offer.interface';
import { SharedAiUseRequest } from '../../domain/models/llm/shared-ai-use-request.interface';
import { SharedAiStatus } from '../../domain/models/llm/shared-ai-status.interface';
import { DataSharedAiService } from '../../infrastructure/api/data-shared-ai.service';

@Injectable({ providedIn: 'root' })
export class SharedAiService {
  private readonly data = inject(DataSharedAiService);
  private readonly value = signal<SharedAiStatus | null>(null);
  private readonly error = signal(false);
  private reading: Subscription | null = null;

  readonly status = this.value.asReadonly();
  readonly failed = this.error.asReadonly();

  offer(): Observable<SharedAiOffer> {
    return this.data.offer();
  }

  use(request: SharedAiUseRequest): Observable<void> {
    return this.data.use(request);
  }

  useOwn(): Observable<void> {
    return this.data.useOwn();
  }

  /** Reads the state unless it is held or being read. */
  ensureLoaded(): void {
    if (this.value() === null && (this.reading === null || this.reading.closed)) this.load();
  }

  load(): void {
    this.reading?.unsubscribe();
    this.reading = this.data.status().subscribe({
      next: (status) => {
        this.value.set(status);
        this.error.set(false);
      },
      error: () => {
        this.value.set(null);
        this.error.set(true);
      },
    });
  }
}
