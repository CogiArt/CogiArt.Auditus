// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Log: changes" of the profile page: what the assistant did and what was saved in the settings, newest first and page by page,
 * each entry with what was changed, the value before and after, its time, from where and how it ended. Read only: nothing can be
 * changed, undone or confirmed here. The tile provides the page service, so the data ends with it.
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { LanguageService } from '@cogiart/common/language';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ChangeLogPageService } from '../../../../application/assistant/change-log-page.service';
import { CHANGE_LOG_PAGE_LINKS } from '../../../../domain/constants/paging.constants';
import { changeLogEntryOf } from '../../../../domain/helpers/change-log.helper';
import { formatShortTimestamp } from '../../../../domain/helpers/date-format.helper';
import { ChangeLogValue } from '../../../../domain/models/assistant/change-log-value.type';
import { SimplePaginationComponent } from '../../../shared/simple-pagination/simple-pagination.component';

@Component({
  selector: 'app-profile-changes',
  imports: [TranslateModule, SimplePaginationComponent],
  providers: [ChangeLogPageService],
  templateUrl: './profile-changes.component.html',
  styleUrl: './profile-changes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileChangesComponent implements OnInit {
  protected readonly log = inject(ChangeLogPageService);
  private readonly language = inject(LanguageService).language;
  private readonly translate = inject(TranslateService);

  protected readonly pageLinks = CHANGE_LOG_PAGE_LINKS;
  protected readonly rows = computed(() => {
    const language = this.language();
    return this.log.pageItems().map((item) => ({
      entry: changeLogEntryOf(item, language),
      time: formatShortTimestamp(item.createdUtc, language, Date.now()),
    }));
  });

  ngOnInit(): void {
    this.log.load();
  }

  protected shown(value: ChangeLogValue): string {
    return 'key' in value ? this.translate.instant(value.key, value.params) : value.text;
  }
}
