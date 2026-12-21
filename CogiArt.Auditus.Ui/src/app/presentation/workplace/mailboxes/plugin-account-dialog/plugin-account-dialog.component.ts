// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that adds an account of an installed channel plugin, or replaces the secret values of a plugin account that needs a new
 * sign-in. The form is built from the plugin's fields as the API delivers them in the UI language (label, help, required, longest
 * value): a host or text field is a text input, a secret field a password input that password managers leave alone, with one hidden
 * user name of its own in front. Every field says who sees its value: a text or host field is visible to the plugin (a plugin could ask
 * for a key in a text field), a secret field never is. A field of a type this UI does not know stops the form with a sentence instead
 * of guessing. Renewing shows only the secret fields. Ids of the inputs come from the position, never from the plugin. Every text of the plugin is only
 * interpolated. Says that a new account only notifies, without AI (the owner can switch AI on per account later), and that Auditus reads
 * only what is addressed to the owner. A required field left empty is named before sending, and so is a value longer than the plugin's
 * limit (the inputs never cut a value, so a pasted token is never shortened silently; the API checks the limit again). Values are
 * looked up only as own entries of the field key, so a key such as `constructor` never reads an inherited member. The secret values are emptied before the
 * request leaves (so also after every answer), on cancel and when the dialog ends. A refused field is marked and named. While the request
 * runs the dialog cannot be closed or sent again; when the session ends or the page ends, it closes by itself. Open it with
 * openGuardedDialog, the page's injector, a static backdrop, dismissWhenOwnerEnds false and canLeave = allowDismiss(), and configure() it.
 * @param request - New account of a plugin or the renewal of a stored account; set by configure()
 * @param values - The typed value per field key
 * @param displayName - The typed name of the account; empty = the name the API chooses
 * @param missingKey - Key of the first required field left empty; null when there is none
 * @param tooLong - Key and limit of the first value longer than its field allows; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { PluginAccountFlowService } from '../../../../application/channel-plugins/plugin-account-flow.service';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { pluginSecretIdentity } from '../../../../domain/helpers/secret-identity.helper';
import { ChannelPluginFieldType } from '../../../../domain/models/channel-plugins/channel-plugin-field-type.type';
import { ChannelPluginField } from '../../../../domain/models/channel-plugins/channel-plugin-field.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { PluginAccountRequest } from './plugin-account-request.type';
import { PluginAccountResult } from './plugin-account-result.interface';

const SECRET_TYPE: ChannelPluginFieldType = 'secret';
const KNOWN_TYPES: readonly ChannelPluginFieldType[] = ['host', 'text', SECRET_TYPE];
const FIELD_ID_PREFIX = 'plugin-account-field-';

@Component({
  selector: 'app-plugin-account-dialog',
  imports: [TranslateModule, ExplanationComponent, PasswordInputComponent, UsernameHintComponent],
  providers: [PluginAccountFlowService],
  templateUrl: './plugin-account-dialog.component.html',
  styleUrl: './plugin-account-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PluginAccountDialogComponent {
  readonly flow = inject(PluginAccountFlowService);
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private left = false;
  private sentName = '';

  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly request = signal<PluginAccountRequest | null>(null);
  readonly values = signal<Readonly<Record<string, string>>>({});
  readonly displayName = signal('');
  readonly missingKey = signal<string | null>(null);
  readonly tooLong = signal<{ readonly key: string; readonly max: number } | null>(null);

  readonly renewing = computed(() => this.request()?.mode === 'renew');
  readonly fields = computed(() => {
    const request = this.request();
    if (request === null) return [];
    return request.mode === 'renew' ? request.plugin.fields.filter((field) => field.type === SECRET_TYPE) : request.plugin.fields;
  });
  readonly supported = computed(() => this.fields().every((field) => KNOWN_TYPES.includes(field.type)));
  readonly firstSecretIndex = computed(() => this.fields().findIndex((field) => field.type === SECRET_TYPE));
  readonly identity = computed(() => {
    const request = this.request();
    if (request === null) return '';
    return pluginSecretIdentity(request.plugin.id, request.mode === 'renew' ? request.displayName : this.displayName());
  });
  readonly refusedLabel = computed(() => this.labelOf(this.flow.refusedField()));
  readonly missingLabel = computed(() => this.labelOf(this.missingKey()));
  readonly tooLongLabel = computed(() => this.labelOf(this.tooLong()?.key ?? null));

  constructor() {
    inject(DestroyRef).onDestroy(() => this.clearSecrets());
    effect(() => {
      const done = this.flow.created() !== null || this.flow.renewed();
      if (done || this.flow.sessionEnded() || this.page.gone()) untracked(() => this.leave());
    });
  }

  configure(request: PluginAccountRequest): void {
    this.request.set(request);
  }

  fieldId(index: number): string {
    return FIELD_ID_PREFIX + index;
  }

  valueOf(key: string): string {
    return ownValue(this.values(), key);
  }

  setValue(key: string, value: string): void {
    this.values.update((current) => ({ ...current, [key]: value }));
    this.missingKey.set(null);
    this.tooLong.set(null);
    this.flow.clearRefusal();
  }

  isInvalid(field: ChannelPluginField): boolean {
    return this.flow.refusedField() === field.key || this.missingKey() === field.key || this.tooLong()?.key === field.key;
  }

  submit(event: Event): void {
    event.preventDefault();
    const request = this.request();
    if (request === null || this.flow.busy() || !this.supported()) return;
    const values = this.trimmedValues();
    const missing = this.fields().find((field) => field.required && ownValue(values, field.key) === '');
    const tooLong = missing === undefined ? this.firstTooLong(values) : null;
    this.clearSecrets();
    this.missingKey.set(missing?.key ?? null);
    this.tooLong.set(tooLong);
    if (missing !== undefined || tooLong !== null) return;
    if (request.mode === 'renew') {
      this.flow.renew(request.accountId, values);
      return;
    }
    const name = this.displayName().trim();
    this.sentName = name;
    this.flow.create({ pluginId: request.plugin.id, ...(name === '' ? {} : { displayName: name }), values });
  }

  allowDismiss(): boolean {
    if (this.flow.busy()) return false;
    this.clearSecrets();
    return true;
  }

  cancel(): void {
    if (this.allowDismiss()) this.leave();
  }

  private firstTooLong(values: Readonly<Record<string, string>>): { readonly key: string; readonly max: number } | null {
    for (const field of this.fields()) {
      if (field.maxLength !== null && ownValue(values, field.key).length > field.maxLength) return { key: field.key, max: field.maxLength };
    }
    return null;
  }

  private trimmedValues(): Record<string, string> {
    const current = this.values();
    return Object.fromEntries(this.fields().map((field) => [field.key, ownValue(current, field.key).trim()]));
  }

  private clearSecrets(): void {
    const secretKeys = new Set(this.fields().filter((field) => field.type === SECRET_TYPE).map((field) => field.key));
    this.values.update((current) => Object.fromEntries(Object.entries(current).filter(([key]) => !secretKeys.has(key))));
  }

  private labelOf(key: string | null): string {
    if (key === null) return '';
    return this.fields().find((field) => field.key === key)?.label ?? key;
  }

  private leave(): void {
    if (this.left) return;
    this.left = true;
    this.clearSecrets();
    const result = this.resultOf();
    if (result === null) {
      this.activeModal.dismiss();
      return;
    }
    this.activeModal.close(result);
  }

  private resultOf(): PluginAccountResult | null {
    const request = this.request();
    if (request === null) return null;
    if (request.mode === 'renew') return this.flow.renewed() ? { accountId: request.accountId, displayName: request.displayName, renewed: true } : null;
    const created = this.flow.created();
    if (created === null) return null;
    return { accountId: created.id, displayName: this.sentName !== '' ? this.sentName : created.displayName, renewed: false };
  }
}

function ownValue(values: Readonly<Record<string, string>>, key: string): string {
  return Object.hasOwn(values, key) ? values[key] : '';
}
