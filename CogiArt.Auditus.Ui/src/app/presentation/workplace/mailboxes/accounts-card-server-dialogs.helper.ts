// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The server account dialogs of the accounts card (Discourse forum and Misskey server): openDiscourseAccount and openMisskeyAccount
 * open the dialog for a new account or for a new key of an existing one with the card's injector, so it shares the page service. After a
 * new account a toast names it and the card reads its list again; after a new key the card's renewal follow-up runs (the connection
 * test); a dismissed dialog lets the card read its list again unless the session ended.
 * @param context - The card's modal service, injector and follow-ups
 * @param request - New account, or a new key for the account with its forum or server
 */
import { TranslateService } from '@ngx-translate/core';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { LARGE_DIALOG } from '../../shared/dialog/dialog-sizes.constants';
import { shownAccountName } from '../../shared/account-name/shown-account-name.helper';
import { ToastService } from '../../toast/toast.service';
import { AccountDialogContext } from './account-dialog-context.interface';
import { DiscourseAddDialogComponent } from './discourse-add-dialog/discourse-add-dialog.component';
import { DiscourseAddRequest } from './discourse-add-dialog/discourse-add-request.type';
import { DiscourseAddResult } from './discourse-add-dialog/discourse-add-result.interface';
import { MisskeyAddDialogComponent } from './misskey-add-dialog/misskey-add-dialog.component';
import { MisskeyAddRequest } from './misskey-add-dialog/misskey-add-request.type';
import { MisskeyAddResult } from './misskey-add-dialog/misskey-add-result.interface';

const DISCOURSE_ADD_DIALOG_TITLE_ID = 'discourse-add-title';
const DISCOURSE_ADDED_KEY = 'discourse-add.added';
const MISSKEY_ADD_DIALOG_TITLE_ID = 'misskey-add-title';
const MISSKEY_ADDED_KEY = 'misskey-add.added';

export function openDiscourseAccount(context: AccountDialogContext, request: DiscourseAddRequest): void {
  openGuardedDialog(context.modal, DiscourseAddDialogComponent, {
    injector: context.injector,
    titleId: DISCOURSE_ADD_DIALOG_TITLE_ID,
    size: LARGE_DIALOG,
    staticBackdrop: true,
    dismissWhenOwnerEnds: false,
    canLeave: (dialog) => dialog.allowDismiss(),
    configure: (dialog) => dialog.configure(request),
  }).result.then(
    (result: DiscourseAddResult) => afterServerAccount(context, result, DISCOURSE_ADDED_KEY),
    () => context.dismissed(),
  );
}

export function openMisskeyAccount(context: AccountDialogContext, request: MisskeyAddRequest): void {
  openGuardedDialog(context.modal, MisskeyAddDialogComponent, {
    injector: context.injector,
    titleId: MISSKEY_ADD_DIALOG_TITLE_ID,
    size: LARGE_DIALOG,
    staticBackdrop: true,
    dismissWhenOwnerEnds: false,
    canLeave: (dialog) => dialog.allowDismiss(),
    configure: (dialog) => dialog.configure(request),
  }).result.then(
    (result: MisskeyAddResult) => afterServerAccount(context, result, MISSKEY_ADDED_KEY),
    () => context.dismissed(),
  );
}

function afterServerAccount(context: AccountDialogContext, result: DiscourseAddResult | MisskeyAddResult, addedKey: string): void {
  if (result.renewed) {
    context.renewed(result.accountId);
    return;
  }
  const translate = context.injector.get(TranslateService);
  context.injector.get(ToastService).showSuccess(translate.instant(addedKey, { name: shownAccountName(result.displayName, translate) }));
  context.added();
}
