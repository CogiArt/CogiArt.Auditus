// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A small, page-scoped read of the AI providers and models that tells whether the default model can write notes, for the
 * pages that only point to the AI settings (notes, run). It reads once per page, on the first check(); the input bar /bar,
 * which lives as long as the client shell, reads again with refresh(). When either read
 * fails (also a 401, which the session interceptor handles), it tells nothing, rather than a wrong warning. It always asks whether
 * a model of the common settings is chosen: then that choice decides, the own model does not matter, and a paused choice (reported
 * in the bell) is never ready. When only that question fails, the own problem is still told, but nothing counts as ready. Provided by
 * the page component, so the answer ends with the page; nothing is kept in a root service.
 * @param problem - Why the default model cannot write notes; null when it can, before the answer, or when a read failed
 * @param ready - True only when both reads worked and the chosen model can write notes
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, forkJoin, of, Subscription } from 'rxjs';
import { defaultModelProblem } from '../../domain/helpers/default-model-readiness.helper';
import { DefaultModelProblem } from '../../domain/models/llm/default-model-problem.interface';
import { SharedAiStatus } from '../../domain/models/llm/shared-ai-status.interface';
import { DataLlmSettingsService } from '../../infrastructure/api/data-llm-settings.service';
import { DataSharedAiService } from '../../infrastructure/api/data-shared-ai.service';

@Injectable()
export class NoteWritingReadinessService {
  private readonly llm = inject(DataLlmSettingsService);
  private readonly shared = inject(DataSharedAiService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly found = signal<DefaultModelProblem | null>(null);
  private readonly fine = signal(false);
  private started = false;
  private reading: Subscription | null = null;

  readonly problem = this.found.asReadonly();
  readonly ready = this.fine.asReadonly();

  check(): void {
    if (!this.started) this.refresh();
  }

  refresh(): void {
    this.started = true;
    this.reading?.unsubscribe();
    this.reading = forkJoin([this.llm.providers(), this.llm.models(), this.shared.status().pipe(catchError(() => of(null)))])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ([providers, models, shared]) => this.judge(defaultModelProblem(providers, models), shared),
        error: () => this.found.set(null),
      });
  }

  private judge(own: DefaultModelProblem | null, shared: SharedAiStatus | null): void {
    const choice = shared?.choice ?? null;
    this.found.set(choice === null ? own : null);
    this.fine.set(shared !== null && (choice === null ? own === null : choice.pause === 'None'));
  }
}
