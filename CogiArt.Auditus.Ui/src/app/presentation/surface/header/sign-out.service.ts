// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The sign-out of the header. It asks first, because the API then ends every sign-in of the owner everywhere; the question names the
 * code of the authenticator app besides the password when one is set up, or when that cannot be read in time, or the other app
 * once the sign-in was handed over. Only a confirmed sign-out (204) opens the sign-in page; a failed one, and one without an answer in
 * time, says that the owner may still be signed in. The latter stays on its way: the API may still end the session, and a late
 * confirmation still opens the sign-in page, unless a sign-in or setup page is already open. The question dialog is loaded when
 * the sign-out is clicked, so it stays out of the initial bundle; when it cannot be loaded, the same "may still be signed in" error
 * shows, and when the frame ends before it is loaded, no dialog opens. The shell provides it, so it ends with the frame.
 * @param busy - True while the question is open or the sign-out runs
 */
import { DestroyRef, inject, Injectable, Injector, signal, Type } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateService } from '@ngx-translate/core';
import { AsyncSubject, catchError, finalize, forkJoin, from, of, timeout } from 'rxjs';
import { SecondFactorService } from '../../../application/session/second-factor.service';
import { SIGN_OUT_ERROR_KEY } from '../../../application/session/session-error-keys.constants';
import { SessionService } from '../../../application/session/session.service';
import { LOGIN_URL } from '../../../domain/constants/app-paths.constants';
import { isAuthPageUrl } from '../../../domain/helpers/return-url.helper';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import type { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { ToastService } from '../../toast/toast.service';
import { SIGN_OUT_WAIT_MS } from './sign-out.constants';

const SIGN_OUT_KEY = 'header.sign-out';
const SIGN_OUT_QUESTION_KEY = 'header.sign-out-question';
const SIGN_OUT_QUESTION_TOTP_KEY = 'header.sign-out-question-totp';
const SIGN_OUT_QUESTION_AT_HOUSE_KEY = 'header.sign-out-question-at-house';

@Injectable()
export class SignOutService {
  private readonly session = inject(SessionService);
  private readonly secondFactor = inject(SecondFactorService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  private readonly running = signal(false);
  readonly busy = this.running.asReadonly();

  ask(): void {
    if (this.running()) return;
    this.running.set(true);
    forkJoin({
      dialog: from(import('../../shared/confirm-dialog/confirm-dialog.component')),
      factor: this.secondFactor.status().pipe(
        timeout(SIGN_OUT_WAIT_MS),
        catchError(() => of(null)),
      ),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ dialog, factor }) =>
          this.openQuestion(dialog.ConfirmDialogComponent, this.questionKey(factor?.totpEnabled !== false)),
        error: () => {
          this.running.set(false);
          this.toast.showError(this.translate.instant(SIGN_OUT_ERROR_KEY));
        },
      });
  }

  private questionKey(totpEnabled: boolean): string {
    if (this.session.signInAtHouse()) return SIGN_OUT_QUESTION_AT_HOUSE_KEY;
    return totpEnabled ? SIGN_OUT_QUESTION_TOTP_KEY : SIGN_OUT_QUESTION_KEY;
  }

  private openQuestion(dialogType: Type<ConfirmDialogComponent>, questionKey: string): void {
    const dialog = openGuardedDialog(this.modal, dialogType, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: SIGN_OUT_KEY,
          message: this.translate.instant(questionKey),
          confirmKey: SIGN_OUT_KEY,
        }),
    });
    dialog.result.then(
      () => this.send(),
      () => this.running.set(false),
    );
  }

  private send(): void {
    const ended = new AsyncSubject<void>();
    this.session.logout().subscribe(ended);
    // The wait only ends the busy state and says so. The sign-in page follows the confirmation itself, however late it comes.
    ended.subscribe({ next: () => this.openSignIn(), error: () => undefined });
    ended
      .pipe(
        timeout(SIGN_OUT_WAIT_MS),
        finalize(() => this.running.set(false)),
      )
      .subscribe({
        error: () => this.toast.showError(this.translate.instant(SIGN_OUT_ERROR_KEY)),
      });
  }

  private openSignIn(): void {
    const navigation = this.router.currentNavigation();
    const page = navigation ? this.router.serializeUrl(navigation.finalUrl ?? navigation.extractedUrl) : this.router.url;
    if (!isAuthPageUrl(page)) void this.router.navigateByUrl(LOGIN_URL);
  }
}
