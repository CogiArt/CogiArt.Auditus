// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The card "AI from the common settings" of the AI section: which AI is in use (the own providers by default), a look at what the
 * common settings offer, and taking one model over or going back, each after a confirmation. A look stores nothing and shows no key.
 * Inside a page of several apps the look works there and a switch opens Auditus' own page. A paused choice says why and what to do.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { SharedAiService } from '../../../../application/ai-settings/shared-ai.service';
import { errorKeyFor } from '../../../../domain/helpers/error-key.helper';
import { sharedAiOptions } from '../../../../domain/helpers/shared-ai-options.helper';
import { SharedAiOffer } from '../../../../domain/models/llm/shared-ai-offer.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ConfirmDialogOptions } from '../../../shared/confirm-dialog/confirm-dialog-options.interface';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { OwnPageOnlyDirective } from '../../../shared/own-page-only/own-page-only.directive';
import { SETTINGS_OWN_PAGE_PATHS } from '../../settings/settings-frame.constants';
import { SHARED_AI_ERROR_KEYS, SHARED_AI_OUTCOME_KEYS, SHARED_AI_PAUSE_EFFECT_KEYS, SHARED_AI_PAUSE_KEYS } from './shared-ai-text-keys.constants';

@Component({
  selector: 'app-shared-ai-card',
  imports: [TranslateModule, OwnPageOnlyDirective],
  templateUrl: './shared-ai-card.component.html',
  styleUrl: './shared-ai-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SharedAiCardComponent implements OnInit {
  private readonly shared = inject(SharedAiService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly ownPage = SETTINGS_OWN_PAGE_PATHS.ai;
  protected readonly status = this.shared.status;
  protected readonly failed = this.shared.failed;
  protected readonly offer = signal<SharedAiOffer | null>(null);
  protected readonly selected = signal(0);
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);

  protected readonly choice = computed(() => this.status()?.choice ?? null);
  protected readonly pauseKey = computed(() => {
    const pause = this.choice()?.pause;
    return pause === undefined || pause === 'None' ? null : SHARED_AI_PAUSE_KEYS[pause];
  });
  protected readonly effectKey = computed(() => {
    const pause = this.choice()?.pause;
    return (pause === undefined || pause === 'None' ? undefined : SHARED_AI_PAUSE_EFFECT_KEYS[pause]) ?? 'ai-settings.shared.pause.effect';
  });
  protected readonly looking = signal(false);
  protected readonly options = computed(() => sharedAiOptions(this.offer()));
  protected readonly outcomeKey = computed(() => {
    const offer = this.offer();
    if (offer === null) return null;
    if (offer.outcome !== 'Content') return SHARED_AI_OUTCOME_KEYS[offer.outcome];
    return this.options().length === 0 ? 'ai-settings.shared.nothing' : null;
  });

  ngOnInit(): void {
    this.shared.load();
  }

  protected reload(): void {
    this.shared.load();
  }

  protected look(): void {
    if (this.busy()) return;
    this.begin();
    this.offer.set(null);
    this.looking.set(true);
    this.shared
      .offer()
      .pipe(
        finalize(() => {
          this.busy.set(false);
          this.looking.set(false);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (offer) => {
          this.selected.set(0);
          this.offer.set(offer);
        },
        error: (error: HttpErrorResponse) => this.errorKey.set(errorKeyFor(error.status, SHARED_AI_ERROR_KEYS)),
      });
  }

  protected use(): void {
    const option = this.options()[this.selected()];
    if (this.busy() || option === undefined) return;
    const params = { provider: option.providerName, address: option.address, model: option.modelName, apiModelId: option.apiModelId };
    this.confirm(
      { titleKey: 'ai-settings.shared.confirm.title', message: this.translate.instant('ai-settings.shared.confirm.message', params), confirmKey: 'ai-settings.shared.confirm.button', multiline: true },
      () =>
        this.shared.use({
          providerId: option.providerId,
          address: option.address,
          modelId: option.modelId,
          apiModelId: option.apiModelId,
        }),
    );
  }

  protected useOwn(): void {
    if (this.busy()) return;
    this.confirm(
      { titleKey: 'ai-settings.shared.own.title', message: this.translate.instant('ai-settings.shared.own.message'), confirmKey: 'ai-settings.shared.own.button' },
      () => this.shared.useOwn(),
    );
  }

  private confirm(options: ConfirmDialogOptions, write: () => Observable<void>): void {
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (shown) => shown.configure(options),
    });
    dialog.result.then(
      () => this.write(write()),
      () => undefined,
    );
  }

  private write(request: Observable<void>): void {
    this.begin();
    request.pipe(finalize(() => this.busy.set(false)), takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.offer.set(null);
        this.shared.load();
      },
      error: (error: HttpErrorResponse) => {
        this.errorKey.set(errorKeyFor(error.status, SHARED_AI_ERROR_KEYS));
        this.offer.set(null);
        this.shared.load();
      },
    });
  }

  private begin(): void {
    this.busy.set(true);
    this.errorKey.set(null);
  }
}
