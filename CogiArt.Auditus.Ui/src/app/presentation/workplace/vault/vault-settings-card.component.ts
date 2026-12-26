// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Channel vault" of the settings page: what the vault is (and that a forgotten vault password loses it), how to install the
 * browser extension, an icon that downloads the packed extension of this installation for the browser the owner is using (Firefox
 * gets the Firefox package, Chrome, Edge, Opera and other Chromium browsers the Chromium package) and a small link to the other
 * package, each as a zip saved under the server's file name through a temporary object address that is revoked at once (a missing
 * package is said in the error line), the status (set up or not, for how many services
 * credentials are stored and their names, in the singular or plural form of the UI language, see pluralKey), the icon that creates a
 * one-time pairing code, the list of paired browsers (the owner's name for the computer, else the browser line with a hint to name
 * it; the browser line under a given name; the last extension version it sent, marked when it is too old) with an icon to name a browser in place, an icon to disconnect an active one after a
 * question and, on a disconnected one only, a trash icon that removes it from the list after a question, and an icon that deletes
 * the vault after a question. The pairing code lives only in one signal of this card, as the text of one element beside the address of Auditus and the
 * time it stops working; it is set to null when that time passes, when a newer code replaces it, when a browser paired with it and
 * when the card is destroyed, and it is never stored, toasted, logged or put into an address. Code and address each have a copy
 * icon: a click puts that text on the clipboard (only then, by the owner's click) and the icon shows a check mark for a moment; a
 * refused clipboard says so in the error line. While a code is shown the card reads the overview again every few seconds (quietly,
 * without an error flash); a browser that is active now and was not when the code was shown counts as paired: the code goes away
 * and a toast names the browser. The overview is also read again quietly when the window gets the focus back or the page becomes
 * visible, so logins stored in the extension show without a reload. The card provides the page service, so the data ends with it.
 * @param extensionTarget - The package that fits the browser the owner is using
 * @param otherExtensionTarget - The package the small link offers
 * @param busy - A pairing code, a download or a deletion is being asked for or sent
 * @param busyDeviceId - The browser whose disconnect or removal is being asked or sent, or whose new name is being sent; null when none
 * @param editingId - The browser whose name is being edited; null when none
 * @param draftLabel - The name typed in the editor
 * @param errorKey - i18n key of the refusal of the last action; null when there is none
 * @param pairing - The code on show; null when there is none
 * @param expiryTimer - The timer that takes the code away when it stops working
 * @param copied - The text whose copy icon shows the check mark; null when none
 * @param activeBeforeCode - The ids of the browsers that were active when the code was shown; null until the overview is known
 */
import { injectOwnOrigin } from '../../shared/own-page-only/own-origin.helper';
import { kcReportUnsavedInput } from '@cogiart/common/core';
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, Injector, OnInit, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { filter, finalize, fromEvent, merge, Observable, Subscription } from 'rxjs';
import { WAIT } from '../../../application/polling/wait.token';
import { VAULT_PAIRING_POLL_INTERVAL_MS } from '../../../domain/constants/polling.constants';
import {
  activeVaultDeviceIds,
  newlyPairedVaultDevice,
  vaultDeviceDisplayName,
  vaultDeviceLabelOf,
  vaultDeviceLabelRepeatsPlatformLine,
  vaultDevicePlatformLine,
} from '../../../domain/helpers/vault-devices.helper';
import { VAULT_DEVICE_LABEL_MAX_LENGTH, VAULT_SERVICE_NAME_SEPARATOR } from '../../../domain/constants/vault-device.constants';
import { VaultOverview } from '../../../domain/models/vault/vault-overview.interface';
import { copyTextToClipboard } from '../../shared/clipboard/copy-text-to-clipboard.helper';
import { VaultCopyTarget } from './vault-copy-target.type';
import { VaultDeviceActionTexts } from './vault-device-action-texts.interface';
import { LanguageService } from '@cogiart/common/language';
import { WriteResult } from '../../../application/shared/write-result.interface';
import { VaultSettingsPageService } from '../../../application/vault/vault-settings-page.service';
import { VAULT_EXTENSION_FILE_NAMES } from '../../../domain/constants/vault.constants';
import { otherVaultExtensionTarget, vaultExtensionTargetOf } from '../../../domain/helpers/vault-extension-target.helper';
import { VaultExtensionTarget } from '../../../domain/models/vault/vault-extension-target.type';
import { formatShortTimestamp, formatTime, parseTimestamp } from '../../../domain/helpers/date-format.helper';
import { VaultDeviceSummary } from '../../../domain/models/vault/vault-device-summary.interface';
import { VaultPairingCode } from '../../../domain/models/vault/vault-pairing-code.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { IconCommandTone } from '../../shared/icon-command/icon-command-tone.type';
import { ToastService } from '../../toast/toast.service';
import { VAULT_ICONS } from './vault-icons.constants';
import { VAULT_READY_KEYS, VAULT_READY_NONE_KEY } from './vault-status-keys.constants';
import { pluralKey } from '../../../domain/helpers/plural-key.helper';
import { ExplainButtonComponent } from '../../shared/explain-button/explain-button.component';

const REVOKE_TITLE_KEY = 'vault.revoke.title';
const REVOKE_MESSAGE_KEY = 'vault.revoke.message';
const REVOKE_CONFIRM_KEY = 'vault.revoke.confirm';
const REVOKED_KEY = 'vault.revoke.done';
const DELETE_TITLE_KEY = 'vault.delete.title';
const DELETE_MESSAGE_KEY = 'vault.delete.message';
const DELETE_CONFIRM_KEY = 'vault.delete.confirm';
const DELETED_KEY = 'vault.delete.done';
const PAIRED_KEY = 'vault.pairing.paired';
const COPY_FAILED_KEY = 'vault.pairing.copy-failed';
const RENAMED_KEY = 'vault.devices.renamed';
const REMOVE_TITLE_KEY = 'vault.remove.title';
const REMOVE_MESSAGE_KEY = 'vault.remove.message';
const REMOVE_CONFIRM_KEY = 'vault.remove.confirm';
const REMOVED_KEY = 'vault.remove.done';
const LABEL_MISSING_KEY = 'vault.devices.label-missing';
const COPIED_MARK_MS = 2000;
const HIDDEN = 'hidden';
const DOWNLOAD_HINT_KEYS: Readonly<Record<VaultExtensionTarget, string>> = {
  chromium: 'vault.download.hint-chromium',
  firefox: 'vault.download.hint-firefox',
};
const DOWNLOAD_OTHER_KEYS: Readonly<Record<VaultExtensionTarget, string>> = {
  chromium: 'vault.download.other-chromium',
  firefox: 'vault.download.other-firefox',
};

@Component({
  selector: 'app-vault-settings-card',
  imports: [ExplainButtonComponent, TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
  providers: [VaultSettingsPageService],
  templateUrl: './vault-settings-card.component.html',
  styleUrl: './vault-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VaultSettingsCardComponent implements OnInit {
  protected readonly page = inject(VaultSettingsPageService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;

  protected readonly icons = VAULT_ICONS;
  private readonly document = inject(DOCUMENT);
  protected readonly address = injectOwnOrigin() ?? '';
  protected readonly extensionTarget = vaultExtensionTargetOf(this.document.defaultView?.navigator.userAgent ?? '');
  protected readonly otherExtensionTarget = otherVaultExtensionTarget(this.extensionTarget);
  protected readonly downloadHintKey = DOWNLOAD_HINT_KEYS[this.extensionTarget];
  protected readonly downloadOtherKey = DOWNLOAD_OTHER_KEYS[this.otherExtensionTarget];
  protected readonly pairTone = computed<IconCommandTone>(() =>
    this.page.answered() && this.page.overview()?.devices.every((device) => device.revokedUtc !== null) === true ? 'attention' : 'default',
  );

  protected readonly labelMaxLength = VAULT_DEVICE_LABEL_MAX_LENGTH;
  protected readonly displayName = vaultDeviceDisplayName;
  protected readonly platformLine = vaultDevicePlatformLine;
  protected readonly labelRepeatsPlatform = vaultDeviceLabelRepeatsPlatformLine;
  protected readonly readyKey = computed(() => {
    const count = this.page.overview()?.entryCount ?? 0;
    return count === 0 ? VAULT_READY_NONE_KEY : pluralKey(VAULT_READY_KEYS, count, this.language());
  });
  protected readonly serviceList = computed(() => this.page.overview()?.serviceNames.join(VAULT_SERVICE_NAME_SEPARATOR) ?? '');
  protected readonly busy = signal(false);
  protected readonly busyDeviceId = signal<string | null>(null);
  protected readonly editingId = signal<string | null>(null);
  protected readonly draftLabel = signal('');
  protected readonly errorKey = signal<string | null>(null);
  protected readonly pairing = signal<VaultPairingCode | null>(null);
  protected readonly copied = signal<VaultCopyTarget | null>(null);
  private readonly wait = inject(WAIT);
  private expiryTimer: ReturnType<typeof setTimeout> | null = null;
  private copiedMark: Subscription | null = null;
  private poll: Subscription | null = null;
  private activeBeforeCode: ReadonlySet<string> | null = null;
  private destroyed = false;

  constructor() {
    kcReportUnsavedInput({ once: () => this.pairing() !== null });
    this.destroyRef.onDestroy(() => {
      this.destroyed = true;
      this.clearPairing();
      this.clearCopied();
    });
    effect(() => {
      const overview = this.page.overview();
      if (overview !== null) untracked(() => this.watchPairing(overview));
    });
    const view = this.document.defaultView;
    if (view !== null) {
      merge(fromEvent(view, 'focus'), fromEvent(this.document, 'visibilitychange'))
        .pipe(
          filter(() => this.document.visibilityState !== HIDDEN),
          takeUntilDestroyed(this.destroyRef),
        )
        .subscribe(() => this.page.refresh());
    }
  }

  ngOnInit(): void {
    this.page.load();
  }

  protected time(value: string | null): string {
    return formatShortTimestamp(value, this.language(), Date.now());
  }

  protected expiresAt(code: VaultPairingCode): string {
    return formatTime(code.expiresUtc, this.language());
  }

  protected copy(target: VaultCopyTarget, text: string): void {
    this.errorKey.set(null);
    void copyTextToClipboard(text).then((done) => {
      if (this.destroyed) return;
      this.clearCopied();
      if (!done) {
        this.errorKey.set(COPY_FAILED_KEY);
        return;
      }
      this.copied.set(target);
      this.copiedMark = this.wait(COPIED_MARK_MS).subscribe(() => this.clearCopied());
    });
  }

  protected downloadExtension(target: VaultExtensionTarget): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .downloadExtension(target)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.file === null) {
          this.errorKey.set(result.errorKey);
          return;
        }
        this.save(result.file, VAULT_EXTENSION_FILE_NAMES[target]);
      });
  }

  protected createCode(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .createPairingCode()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.errorKey !== null) {
          this.errorKey.set(result.errorKey);
          return;
        }
        if (result.code !== null) this.showCode(result.code);
      });
  }

  protected revoke(device: VaultDeviceSummary): void {
    this.confirmDeviceAction(
      device,
      { titleKey: REVOKE_TITLE_KEY, messageKey: REVOKE_MESSAGE_KEY, confirmKey: REVOKE_CONFIRM_KEY, doneKey: REVOKED_KEY },
      (id) => this.page.revokeDevice(id),
    );
  }

  protected remove(device: VaultDeviceSummary): void {
    if (device.revokedUtc === null) return;
    this.confirmDeviceAction(
      device,
      { titleKey: REMOVE_TITLE_KEY, messageKey: REMOVE_MESSAGE_KEY, confirmKey: REMOVE_CONFIRM_KEY, doneKey: REMOVED_KEY },
      (id) => this.page.removeDevice(id),
    );
  }

  protected startRename(device: VaultDeviceSummary): void {
    if (this.busyDeviceId() !== null) return;
    this.errorKey.set(null);
    this.draftLabel.set(device.label ?? '');
    this.editingId.set(device.id);
  }

  protected cancelRename(): void {
    if (this.busyDeviceId() !== null) return;
    this.editingId.set(null);
  }

  protected saveRename(device: VaultDeviceSummary): void {
    if (this.busyDeviceId() !== null) return;
    const label = vaultDeviceLabelOf(this.draftLabel());
    if (label === null) {
      this.errorKey.set(LABEL_MISSING_KEY);
      return;
    }
    this.busyDeviceId.set(device.id);
    this.errorKey.set(null);
    this.page
      .renameDevice(device.id, label)
      .pipe(
        finalize(() => this.busyDeviceId.set(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) =>
        this.accept(result, () => {
          this.editingId.set(null);
          this.toast.showSuccess(this.translate.instant(RENAMED_KEY));
        }),
      );
  }

  protected deleteVault(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: DELETE_TITLE_KEY,
          message: this.translate.instant(DELETE_MESSAGE_KEY),
          confirmKey: DELETE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.sendDelete(),
      () => this.busy.set(false),
    );
  }

  private save(file: Blob, fileName: string): void {
    const url = URL.createObjectURL(file);
    const link = this.document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    URL.revokeObjectURL(url);
  }

  private showCode(code: VaultPairingCode): void {
    this.clearPairing();
    const expires = parseTimestamp(code.expiresUtc);
    const remainingMs = expires === null ? 0 : expires.getTime() - Date.now();
    if (remainingMs <= 0) return;
    const overview = this.page.overview();
    this.activeBeforeCode = overview === null ? null : activeVaultDeviceIds(overview);
    this.pairing.set(code);
    this.expiryTimer = setTimeout(() => this.clearPairing(), remainingMs);
    this.schedulePoll();
  }

  private schedulePoll(): void {
    this.poll = this.wait(VAULT_PAIRING_POLL_INTERVAL_MS).subscribe(() => {
      if (this.pairing() === null) return;
      if (this.document.visibilityState !== HIDDEN) this.page.refresh();
      this.schedulePoll();
    });
  }

  private watchPairing(overview: VaultOverview): void {
    if (this.pairing() === null) return;
    if (this.activeBeforeCode === null) {
      this.activeBeforeCode = activeVaultDeviceIds(overview);
      return;
    }
    const paired = newlyPairedVaultDevice(overview, this.activeBeforeCode);
    if (paired === null) return;
    this.clearPairing();
    this.toast.showSuccess(this.translate.instant(PAIRED_KEY, { name: vaultDeviceDisplayName(paired) }));
  }

  private clearPairing(): void {
    if (this.expiryTimer !== null) clearTimeout(this.expiryTimer);
    this.expiryTimer = null;
    this.poll?.unsubscribe();
    this.poll = null;
    this.activeBeforeCode = null;
    this.pairing.set(null);
    if (this.copied() === 'code') this.clearCopied();
  }

  private clearCopied(): void {
    this.copiedMark?.unsubscribe();
    this.copiedMark = null;
    this.copied.set(null);
  }

  private confirmDeviceAction(
    device: VaultDeviceSummary,
    texts: VaultDeviceActionTexts,
    send: (id: string) => Observable<WriteResult>,
  ): void {
    if (this.busyDeviceId() !== null) return;
    this.busyDeviceId.set(device.id);
    this.errorKey.set(null);
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: texts.titleKey,
          message: this.translate.instant(texts.messageKey, { name: vaultDeviceDisplayName(device) }),
          confirmKey: texts.confirmKey,
        }),
    });
    dialog.result.then(
      () => this.sendDeviceAction(send(device.id), texts.doneKey),
      () => this.busyDeviceId.set(null),
    );
  }

  private sendDeviceAction(write: Observable<WriteResult>, doneKey: string): void {
    write
      .pipe(
        finalize(() => this.busyDeviceId.set(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.accept(result, () => this.toast.showSuccess(this.translate.instant(doneKey))));
  }

  private sendDelete(): void {
    this.page
      .deleteVault()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.accept(result, () => this.toast.showSuccess(this.translate.instant(DELETED_KEY))));
  }

  private accept(result: WriteResult, onSaved: () => void): void {
    if (result.sessionEnded) return;
    if (result.errorKey !== null) {
      this.errorKey.set(result.errorKey);
      return;
    }
    onSaved();
  }
}
