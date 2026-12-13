// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The form of the card "Ausgeblendete Absender" that adds a rule without a mail note: the choice "Eine Adresse" or "Ganze Domain"
 * (one address at the start), the field for the address or the domain, and the optional "Wort im Betreff". While the whole domain is
 * chosen a warning says that every address of it is hidden. Enter or the save icon sends one request (the sender and the word
 * trimmed; an empty sender is refused here without a request); while it runs the fields are frozen. A twin or an invalid sender shows
 * its text at its field, a rule that a broader rule already covers names that rule, any other refusal (a recognised service's whole
 * domain, a full list, a recovery-code session, Distill does not answer) one text for the form. A success shows a toast (with how many
 * narrower rules the new rule took over) and emits closed; the cancel icon and Escape emit closed without a request. The writes go
 * through the page service of the card.
 * @param wholeDomain - The whole domain is hidden instead of one address
 * @param sender - The text of the field for the address or the domain
 * @param subjectPhrase - The text of the field "Wort im Betreff"
 * @param busy - The request runs
 * @param senderErrorKey - i18n key of the refusal of the sender; null when there is none
 * @param subjectErrorKey - i18n key of the refusal of the word; null when there is none
 * @param errorKey - i18n key of any other refusal; null when there is none
 * @param closed - Emits when the form is to close (saved or cancelled)
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SenderBlockRulesPageService } from '../../../application/sender-block/sender-block-rules-page.service';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { SenderBlockErrorKeys } from '../../../domain/constants/sender-block-error-keys.constants';
import { SENDER_BLOCK_MERGED_KEY, SenderBlockLimits } from '../../../domain/constants/sender-block.constants';
import { SenderBlockCoveringRule } from '../../../domain/models/sender-block/sender-block-covering-rule.interface';
import { SenderBlockWriteResult } from '../../../domain/models/sender-block/sender-block-write-result.interface';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { coveringRuleParams } from './sender-block-covering.helper';
import { SENDER_BLOCK_ICONS } from './sender-block-icons.constants';


@Component({
  selector: 'app-sender-block-add-form',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './sender-block-add-form.component.html',
  styleUrl: './sender-block-add-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SenderBlockAddFormComponent {
  private readonly page = inject(SenderBlockRulesPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly closed = output();

  protected readonly icons = SENDER_BLOCK_ICONS;
  protected readonly senderMaxLength = SenderBlockLimits.SENDER_MAX_LENGTH;
  protected readonly subjectMaxLength = SenderBlockLimits.SUBJECT_PHRASE_MAX_LENGTH;

  protected readonly wholeDomain = signal(false);
  protected readonly sender = signal('');
  protected readonly subjectPhrase = signal('');
  protected readonly busy = signal(false);
  protected readonly senderErrorKey = signal<string | null>(null);
  protected readonly subjectErrorKey = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);
  private readonly coveringRule = signal<SenderBlockCoveringRule | null>(null);

  protected readonly errorParams = computed(() => coveringRuleParams(this.coveringRule(), this.translate));

  private readonly senderInput = viewChild<ElementRef<HTMLInputElement>>('senderInput');

  constructor() {
    afterNextRender(() => this.senderInput()?.nativeElement.focus(), { injector: inject(Injector) });
  }

  protected setWholeDomain(value: boolean): void {
    this.wholeDomain.set(value);
    this.clearErrors();
  }

  protected setSender(value: string): void {
    this.sender.set(value);
    this.senderErrorKey.set(null);
  }

  protected setSubjectPhrase(value: string): void {
    this.subjectPhrase.set(value);
    this.subjectErrorKey.set(null);
  }

  protected save(event?: Event): void {
    event?.preventDefault();
    if (this.busy()) return;
    this.clearErrors();
    const sender = this.sender().trim();
    if (sender === '') {
      this.senderErrorKey.set(SenderBlockErrorKeys.SENDER_MISSING);
      return;
    }
    const phrase = this.subjectPhrase().trim();
    this.busy.set(true);
    this.page
      .addBySender({ sender, subjectPhrase: phrase === '' ? null : phrase, wholeDomain: this.wholeDomain() })
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.accept(result));
  }

  protected cancel(): void {
    if (!this.busy()) this.closed.emit();
  }

  private accept(result: SenderBlockWriteResult): void {
    if (result.sessionEnded) return;
    this.senderErrorKey.set(result.senderErrorKey);
    this.subjectErrorKey.set(result.subjectErrorKey);
    this.errorKey.set(result.errorKey);
    this.coveringRule.set(result.coveringRule);
    if (result.senderErrorKey !== null || result.subjectErrorKey !== null || result.errorKey !== null) return;
    this.toast.showSuccess(
      result.mergedCount > 0 ? this.translate.instant(SENDER_BLOCK_MERGED_KEY, { count: result.mergedCount }) : this.translate.instant(COMMON_SAVED_KEY),
    );
    this.closed.emit();
  }

  private clearErrors(): void {
    this.senderErrorKey.set(null);
    this.subjectErrorKey.set(null);
    this.errorKey.set(null);
    this.coveringRule.set(null);
  }
}
