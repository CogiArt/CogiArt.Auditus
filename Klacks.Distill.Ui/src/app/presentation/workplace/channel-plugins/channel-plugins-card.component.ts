// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The card "Kanal-Plugins" of the settings section "Konten": the installed channel plugins with name, version, author, whether the
 * package is signed, how many accounts use it and its homepage (a link only when it is a plain https address), and per plugin the icon
 * commands enable or disable, update (choose a ZIP file) and remove. A plugin with accounts is not removed: the card says how many
 * accounts use it (the number of the API counts when it refuses with 409); otherwise removing asks first. The install icon in the head
 * opens the file picker; the chosen ZIP goes to the preview dialog, which shows what the plugin may do before anything is stored. All
 * text of a plugin is untrusted and only interpolated. The list is the shared one of ChannelPluginsStoreService, read when the card
 * starts and whenever the UI language changes (the plugin texts come in that language).
 * @param message - i18n key and parameters of the last refusal or notice of an action; null when there is none
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, ElementRef, inject, Injector, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ChannelPluginAction } from '../../../application/channel-plugins/channel-plugin-action.interface';
import { PLUGIN_DELETE_IN_USE_KEY } from '../../../application/channel-plugins/channel-plugin-text-keys.constants';
import { ChannelPluginsPageService } from '../../../application/channel-plugins/channel-plugins-page.service';
import { ChannelPluginsStoreService } from '../../../application/channel-plugins/channel-plugins-store.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { PLUGIN_PACKAGE_ACCEPT } from '../../../domain/constants/channel-plugins.constants';
import { safePluginHomepage } from '../../../domain/helpers/plugin-homepage.helper';
import { ChannelPluginSummary } from '../../../domain/models/channel-plugins/channel-plugin-summary.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { LARGE_DIALOG } from '../../shared/dialog/dialog-sizes.constants';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { CHANNEL_PLUGINS_ICONS } from './channel-plugins-icons.constants';
import { PluginInstallDialogComponent } from './plugin-install-dialog/plugin-install-dialog.component';
import { PluginInstallResult } from './plugin-install-dialog/plugin-install-result.interface';
import { ChannelPluginsCardMessage } from './channel-plugins-card-message.interface';

const INSTALL_DIALOG_TITLE_ID = 'plugin-install-title';
const INSTALLED_KEY = 'channel-plugins.installed';
const UPDATED_KEY = 'channel-plugins.updated';
const ENABLED_KEY = 'channel-plugins.enabled-done';
const DISABLED_KEY = 'channel-plugins.disabled-done';
const REMOVED_KEY = 'channel-plugins.removed';
const REMOVE_TITLE_KEY = 'channel-plugins.remove.title';
const REMOVE_MESSAGE_KEY = 'channel-plugins.remove.message';
const REMOVE_CONFIRM_KEY = 'channel-plugins.remove.confirm';

@Component({
  selector: 'app-channel-plugins-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
  providers: [ChannelPluginsPageService],
  templateUrl: './channel-plugins-card.component.html',
  styleUrl: './channel-plugins-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChannelPluginsCardComponent {
  protected readonly store = inject(ChannelPluginsStoreService);
  protected readonly page = inject(ChannelPluginsPageService);
  protected readonly icons = CHANNEL_PLUGINS_ICONS;
  protected readonly accept = PLUGIN_PACKAGE_ACCEPT;
  protected readonly message = signal<ChannelPluginsCardMessage | null>(null);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly fileInput = viewChild.required<ElementRef<HTMLInputElement>>('fileInput');

  constructor() {
    const language = inject(LanguageService).language;
    effect(() => {
      language();
      untracked(() => this.store.load());
    });
  }

  protected homepageOf(plugin: ChannelPluginSummary): string | null {
    return safePluginHomepage(plugin.homepage);
  }

  protected isBusy(plugin: ChannelPluginSummary): boolean {
    return this.page.busyIds().has(plugin.id);
  }

  protected chooseFile(): void {
    this.message.set(null);
    const input = this.fileInput().nativeElement;
    input.value = '';
    input.click();
  }

  protected onFileChosen(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.item(0) ?? null;
    input.value = '';
    if (file === null) return;
    openGuardedDialog(this.modal, PluginInstallDialogComponent, {
      injector: this.injector,
      titleId: INSTALL_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (dialog) => dialog.allowDismiss(),
      configure: (dialog) => dialog.configure(file),
    }).result.then(
      (result: PluginInstallResult) => this.toast.showSuccess(this.translate.instant(result.updated ? UPDATED_KEY : INSTALLED_KEY, { name: result.name })),
      () => undefined,
    );
  }

  protected toggle(plugin: ChannelPluginSummary): void {
    this.message.set(null);
    const enabled = !plugin.enabled;
    this.page
      .setEnabled(plugin.id, enabled)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((action) => this.after(action, plugin, enabled ? ENABLED_KEY : DISABLED_KEY));
  }

  protected remove(plugin: ChannelPluginSummary): void {
    this.message.set(null);
    if (plugin.accounts > 0) {
      this.message.set({ key: PLUGIN_DELETE_IN_USE_KEY, name: plugin.name, accounts: plugin.accounts });
      this.store.load();
      return;
    }
    openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (dialog) =>
        dialog.configure({ titleKey: REMOVE_TITLE_KEY, message: this.translate.instant(REMOVE_MESSAGE_KEY, { name: plugin.name }), confirmKey: REMOVE_CONFIRM_KEY }),
    }).result.then(
      () =>
        this.page
          .remove(plugin.id)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe((action) => this.after(action, plugin, REMOVED_KEY)),
      () => undefined,
    );
  }

  private after(action: ChannelPluginAction, plugin: ChannelPluginSummary, doneKey: string): void {
    if (action.done) {
      this.toast.showSuccess(this.translate.instant(doneKey, { name: plugin.name }));
      return;
    }
    if (action.errorKey) this.message.set({ key: action.errorKey, name: plugin.name, accounts: action.accounts ?? plugin.accounts });
  }
}
