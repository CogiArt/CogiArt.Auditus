// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the tile "Log: changes" of the profile page: the action log is read once, newest first, and shown page by page. A
 * failed load becomes an i18n key, a 401 gives none (the sign-in page takes over). Provided by the tile, so the data ends with it.
 * @param items - The entries as the server sent them; null before the first answer
 * @param page - The page that is shown, starting at 1
 * @param pageItems - The entries of that page
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CHANGE_LOG_PAGE_SIZE, FIRST_PAGE } from '../../domain/constants/paging.constants';
import { AssistantActionLogItem } from '../../domain/models/assistant/assistant-action-log-item.interface';
import { DataAssistantActionsService } from '../../infrastructure/api/data-assistant-actions.service';
import { errorKeyOfLoad, toLoadAnswer } from '../shared/load-answer.helper';

@Injectable()
export class ChangeLogPageService {
  private readonly api = inject(DataAssistantActionsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly loaded = signal<readonly AssistantActionLogItem[] | null>(null);
  private readonly error = signal<string | null>(null);
  private readonly pageState = signal(FIRST_PAGE);

  readonly items = this.loaded.asReadonly();
  readonly errorKey = this.error.asReadonly();
  readonly page = this.pageState.asReadonly();
  readonly pageSize = CHANGE_LOG_PAGE_SIZE;
  readonly pageItems = computed(() => {
    const start = (this.pageState() - FIRST_PAGE) * this.pageSize;
    return (this.loaded() ?? []).slice(start, start + this.pageSize);
  });

  load(): void {
    toLoadAnswer(this.api.log())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((answer) => {
        this.error.set(errorKeyOfLoad(answer));
        if (answer.ok) this.loaded.set(answer.value);
      });
  }

  showPage(page: number): void {
    this.pageState.set(page);
  }
}
