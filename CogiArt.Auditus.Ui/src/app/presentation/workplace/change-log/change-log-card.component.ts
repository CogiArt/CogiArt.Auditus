// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Log: changes" of the settings section of the pass: what the assistant did and, of what is changed on the pages, only the
 * automatic reading and its interval, the briefing and the language of the notification messages (recorded when the UI language is
 * changed, not when the notification card saves it), for 30 days and at most 500 entries, newest first and page by page, each entry
 * with what was changed, the value before and after, its time, from where and how it ended. Read only: nothing can be changed, undone
 * or confirmed here; the one command reads the list again, for a change made on the page since it opened. The card provides the page service, so the data ends with it.
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { LanguageService } from '@cogiart/common/language';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ChangeLogPageService } from '../../../application/assistant/change-log-page.service';
import { CHANGE_LOG_PAGE_LINKS } from '../../../domain/constants/paging.constants';
import { changeLogEntryOf } from '../../../domain/helpers/change-log.helper';
import { formatShortTimestamp } from '../../../domain/helpers/date-format.helper';
import { ChangeLogValue } from '../../../domain/models/assistant/change-log-value.type';
import { COMMAND_ICONS } from '../../shared/icon-command/command-icons.constants';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { SimplePaginationComponent } from '../../shared/simple-pagination/simple-pagination.component';

@Component({
  selector: 'app-change-log-card',
  imports: [TranslateModule, SimplePaginationComponent, FaIconComponent, IconCommandDirective],
  providers: [ChangeLogPageService],
  templateUrl: './change-log-card.component.html',
  styleUrl: './change-log-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChangeLogCardComponent implements OnInit {
  protected readonly log = inject(ChangeLogPageService);
  private readonly language = inject(LanguageService).language;
  private readonly translate = inject(TranslateService);

  protected readonly pageLinks = CHANGE_LOG_PAGE_LINKS;
  protected readonly reloadIcon = COMMAND_ICONS.lookUp;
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
