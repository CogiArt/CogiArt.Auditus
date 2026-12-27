// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A small, page-scoped read of the AI providers and models that tells whether the default model can write notes, for the
 * pages that only point to the AI settings (notes, run). It reads once per page, on the first check(); the input bar /bar,
 * which lives as long as the client shell, reads again with refresh(). When either read
 * fails (also a 401, which the session interceptor handles), it tells nothing, rather than a wrong warning. Only when the own
 * default model has a problem it also asks whether a model of the common settings is chosen instead: then the own model does not
 * matter, and a paused choice (reported in the bell) is not ready. Provided by
 * the page component, so the answer ends with the page; nothing is kept in a root service.
 * @param problem - Why the default model cannot write notes; null when it can, before the answer, or when a read failed
 * @param ready - True only when both reads worked and the chosen model can write notes
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, forkJoin, map, of, Subscription, switchMap } from 'rxjs';
import { defaultModelProblem } from '../../domain/helpers/default-model-readiness.helper';
import { DefaultModelProblem } from '../../domain/models/llm/default-model-problem.interface';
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
    this.reading = forkJoin([this.llm.providers(), this.llm.models()])
      .pipe(
        switchMap(([providers, models]) => this.readiness(defaultModelProblem(providers, models))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ problem, ready }) => {
          this.found.set(problem);
          this.fine.set(ready);
        },
        error: () => this.found.set(null),
      });
  }

  private readiness(problem: DefaultModelProblem | null) {
    if (problem === null) return of({ problem, ready: true });
    return this.shared.status().pipe(
      map(({ choice }) => (choice === null ? { problem, ready: false } : { problem: null, ready: choice.pause === 'None' })),
      catchError(() => of({ problem, ready: false })),
    );
  }
}
