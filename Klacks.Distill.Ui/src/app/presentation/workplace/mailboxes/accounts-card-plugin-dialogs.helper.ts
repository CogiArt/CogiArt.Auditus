// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The plugin account actions of the accounts card: openPluginAccount finds the installed plugin of an account (or of the kind dialog's
 * choice) in the shared list and opens the plugin account dialog with the card's injector, so it shares the page service; a plugin that
 * is no longer installed or enabled gets an error toast instead. After an account was added a toast names it (the dialog already read
 * the lists again); after new secrets were stored the card's renewal follow-up runs (the connection test). hasSecretFields tells whether
 * an account of the plugin has secrets that can be replaced.
 * @param context - The card's modal service, injector, plugin list and follow-ups
 * @param pluginId - The plugin id of the account or of the choice
 * @param requestOf - Builds the dialog request from the found plugin
 */
import { TranslateService } from '@ngx-translate/core';
import { ChannelPluginSummary } from '../../../domain/models/channel-plugins/channel-plugin-summary.interface';
import { LARGE_DIALOG } from '../../shared/dialog/dialog-sizes.constants';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { shownAccountName } from '../../shared/account-name/shown-account-name.helper';
import { ToastService } from '../../toast/toast.service';
import { PluginAccountDialogComponent } from './plugin-account-dialog/plugin-account-dialog.component';
import { PluginAccountRequest } from './plugin-account-dialog/plugin-account-request.type';
import { PluginAccountResult } from './plugin-account-dialog/plugin-account-result.interface';
import { PluginDialogContext } from './plugin-dialog-context.interface';

const PLUGIN_ACCOUNT_DIALOG_TITLE_ID = 'plugin-account-title';
const SECRET_FIELD = 'secret';
const ADDED_KEY = 'channel-plugins.account.added';
const PLUGIN_MISSING_KEY = 'channel-plugins.account.error.plugin-missing';

export function installedPluginOf(plugins: readonly ChannelPluginSummary[], pluginId: string | null | undefined): ChannelPluginSummary | null {
  if (!pluginId) return null;
  return plugins.find((plugin) => plugin.id === pluginId) ?? null;
}

export function hasSecretFields(plugin: ChannelPluginSummary | null): boolean {
  return plugin !== null && plugin.fields.some((field) => field.type === SECRET_FIELD);
}

export function openPluginAccount(
  context: PluginDialogContext,
  pluginId: string | null | undefined,
  requestOf: (plugin: ChannelPluginSummary) => PluginAccountRequest,
): void {
  const toast = context.injector.get(ToastService);
  const translate = context.injector.get(TranslateService);
  const plugin = installedPluginOf(context.plugins(), pluginId);
  if (plugin === null || !plugin.enabled) {
    toast.showError(translate.instant(PLUGIN_MISSING_KEY));
    return;
  }
  openGuardedDialog(context.modal, PluginAccountDialogComponent, {
    injector: context.injector,
    titleId: PLUGIN_ACCOUNT_DIALOG_TITLE_ID,
    size: LARGE_DIALOG,
    staticBackdrop: true,
    dismissWhenOwnerEnds: false,
    canLeave: (dialog) => dialog.allowDismiss(),
    configure: (dialog) => dialog.configure(requestOf(plugin)),
  }).result.then(
    (result: PluginAccountResult) => {
      if (result.renewed) {
        context.renewed(result.accountId);
        return;
      }
      toast.showSuccess(translate.instant(ADDED_KEY, { name: shownAccountName(result.displayName, translate) }));
    },
    () => context.dismissed(),
  );
}
