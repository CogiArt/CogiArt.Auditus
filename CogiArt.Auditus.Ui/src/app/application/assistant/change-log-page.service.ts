// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Log: changes" of the settings: the action log, newest first, shown page by page from the first one; a
 * newer read replaces an older one. A failed load becomes an i18n key, a 401 gives none (the sign-in page takes over). Provided by
 * the card, so the data ends with it.
 * @param items - The entries as the server sent them; null before the first answer
 * @param page - The page that is shown, starting at 1
 * @param pageItems - The entries of that page
 */
import { computed, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, switchMap } from 'rxjs';
import { CHANGE_LOG_PAGE_SIZE, FIRST_PAGE } from '../../domain/constants/paging.constants';
import { AssistantActionLogItem } from '../../domain/models/assistant/assistant-action-log-item.interface';
import { DataAssistantActionsService } from '../../infrastructure/api/data-assistant-actions.service';
import { errorKeyOfLoad, toLoadAnswer } from '../shared/load-answer.helper';

@Injectable()
export class ChangeLogPageService {
  private readonly api = inject(DataAssistantActionsService);
  private readonly requests = new Subject<void>();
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

  constructor() {
    this.requests
      .pipe(
        switchMap(() => toLoadAnswer(this.api.log())),
        takeUntilDestroyed(),
      )
      .subscribe((answer) => {
        this.error.set(errorKeyOfLoad(answer));
        if (!answer.ok) return;
        this.loaded.set(answer.value);
        this.pageState.set(FIRST_PAGE);
      });
  }

  load(): void {
    this.requests.next();
  }

  showPage(page: number): void {
    this.pageState.set(page);
  }
}
