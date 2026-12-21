// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the plugin accounts: creating an account of an installed plugin from the values of its fields, and replacing
 * the secret values of an account that needs a new sign-in. Secrets are only sent in the request body, never received and never
 * part of an address.
 * @param body - The plugin id, the optional name and the field values (create), or the secret values only (renew)
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, pluginAccountSecretUrl } from '../../domain/constants/api-routes.constants';
import { CreatePluginAccountRequest } from '../../domain/models/channel-plugins/create-plugin-account-request.interface';
import { PluginAccountCreated } from '../../domain/models/channel-plugins/plugin-account-created.interface';
import { RenewPluginSecretRequest } from '../../domain/models/channel-plugins/renew-plugin-secret-request.interface';

@Injectable({ providedIn: 'root' })
export class DataPluginAccountsService {
  private readonly http = inject(HttpClient);

  create(body: CreatePluginAccountRequest): Observable<PluginAccountCreated> {
    return this.http.post<PluginAccountCreated>(ApiRoutes.PLUGIN_ACCOUNTS, body);
  }

  renewSecret(id: string, body: RenewPluginSecretRequest): Observable<void> {
    return this.http.put<void>(pluginAccountSecretUrl(id), body);
  }
}
