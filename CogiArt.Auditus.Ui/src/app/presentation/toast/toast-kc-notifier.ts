// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Auditus' toast as the CogiArt.Common library sees it (KcNotifier): the library hands over the i18n key of an error text, and the
 * notifier shows its translation as an error toast, as the signed-in frame did for the failed loads and writes of the theme and the UI
 * language before the library showed them itself. A confirmation key (such as common.saved) becomes a success toast.
 * @param textKey - The i18n key of the error or confirmation text to show
 */
import { inject, Injectable } from '@angular/core';
import { KcNotifier } from '@cogiart/common/core';
import { TranslateService } from '@ngx-translate/core';
import { ToastService } from './toast.service';

@Injectable({ providedIn: 'root' })
export class ToastKcNotifier implements KcNotifier {
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  error(textKey: string): void {
    this.translate.get(textKey).subscribe((text: string) => this.toast.showError(text));
  }

  success(textKey: string): void {
    this.translate.get(textKey).subscribe((text: string) => this.toast.showSuccess(text));
  }
}
