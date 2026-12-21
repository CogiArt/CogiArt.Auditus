// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one request of adding a plugin account or of replacing its secret values: create sends the plugin id, the optional name and
 * the values of the fields (the API runs the plugin's check, which reads the user at the channel); renew sends only the secret values
 * of an account that needs a new sign-in (the API checks that they answer the same user). The values pass through into the body only
 * and are never kept here. One request at a time; a done request is never sent again. A refusal becomes one i18n key by its status
 * and, for a 400 that names a field, the key of that field (refusedField); a 401 sets sessionEnded and no text. After a create the
 * account list and the shared plugin list (its account count) are read again. Provided by the plugin account dialog, which is opened
 * with the page's injector.
 * @param busy - True while the request runs
 * @param refusalKey - i18n key of why the last request was refused; null when there is none
 * @param refusedField - Key of the field the API refused; null when it named none
 * @param created - The answer of the create; null before
 * @param renewed - True once new secret values were stored
 * @param sessionEnded - True after a 401
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { CreatePluginAccountRequest } from '../../domain/models/channel-plugins/create-plugin-account-request.interface';
import { PluginAccountCreated } from '../../domain/models/channel-plugins/plugin-account-created.interface';
import { DataPluginAccountsService } from '../../infrastructure/api/data-plugin-accounts.service';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { statusOf } from '../shared/http-status.helper';
import { refusedField } from './channel-plugin-refusal.helper';
import { PLUGIN_ACCOUNT_CREATE_ERROR_KEYS, PLUGIN_ACCOUNT_FIELD_REFUSED_KEY, PLUGIN_ACCOUNT_RENEW_ERROR_KEYS } from './channel-plugin-text-keys.constants';
import { ChannelPluginsStoreService } from './channel-plugins-store.service';

@Injectable()
export class PluginAccountFlowService {
  private readonly api = inject(DataPluginAccountsService);
  private readonly page = inject(MailboxesPageService);
  private readonly store = inject(ChannelPluginsStoreService);
  private readonly destroyRef = inject(DestroyRef);

  readonly busy = signal(false);
  readonly refusalKey = signal<string | null>(null);
  readonly refusedField = signal<string | null>(null);
  readonly created = signal<PluginAccountCreated | null>(null);
  readonly renewed = signal(false);
  readonly sessionEnded = signal(false);

  create(request: CreatePluginAccountRequest): void {
    if (this.busy() || this.created() !== null) return;
    this.send(this.api.create(request), PLUGIN_ACCOUNT_CREATE_ERROR_KEYS, (created) => {
      this.created.set(created);
      this.page.load();
      this.store.load();
    });
  }

  renew(accountId: string, values: Readonly<Record<string, string>>): void {
    if (this.busy() || this.renewed()) return;
    this.send(this.api.renewSecret(accountId, { values }), PLUGIN_ACCOUNT_RENEW_ERROR_KEYS, () => this.renewed.set(true));
  }

  clearRefusal(): void {
    this.refusalKey.set(null);
    this.refusedField.set(null);
  }

  private send<TValue>(request: Observable<TValue>, keys: Readonly<Partial<Record<number, string>>>, done: (value: TValue) => void): void {
    this.busy.set(true);
    this.clearRefusal();
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (value) => {
        this.busy.set(false);
        done(value);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        const status = statusOf(error);
        if (status === HttpStatus.UNAUTHORIZED) {
          this.sessionEnded.set(true);
          return;
        }
        const field = status === HttpStatus.BAD_REQUEST ? refusedField(error) : null;
        this.refusedField.set(field);
        this.refusalKey.set(field === null ? errorKeyFor(status, keys) : PLUGIN_ACCOUNT_FIELD_REFUSED_KEY);
      },
    });
  }
}
