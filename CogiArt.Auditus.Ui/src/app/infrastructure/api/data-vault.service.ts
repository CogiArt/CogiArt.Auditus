// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the owner's channel vault routes: the overview (status and paired browsers), the packed browser extension of one
 * browser family (a zip),
 * a new pairing code, the owner's label of a browser, disconnecting a browser, removing a disconnected browser from the list and
 * deleting the vault. Nothing secret passes here except the pairing code, which is only in the answer of the create call
 * and never in an address. The guard header comes from the interceptor; the fresh sign-in a pairing code or a deletion needs is
 * asked by the fresh-sign-in interceptor. Nothing is repeated: a repeated create would replace the code the owner just saw.
 * @param target - The browser family whose packed extension is downloaded
 * @param id - The id of the browser to name, disconnect or remove
 * @param label - The owner's new label of the browser
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, vaultDeviceRecordUrl, vaultDeviceUrl, vaultExtensionUrl } from '../../domain/constants/api-routes.constants';
import { VaultExtensionTarget } from '../../domain/models/vault/vault-extension-target.type';
import { VaultOverview } from '../../domain/models/vault/vault-overview.interface';
import { VaultPairingCode } from '../../domain/models/vault/vault-pairing-code.interface';

@Injectable({ providedIn: 'root' })
export class DataVaultService {
  private readonly http = inject(HttpClient);

  overview(): Observable<VaultOverview> {
    return this.http.get<VaultOverview>(ApiRoutes.VAULT);
  }

  downloadExtension(target: VaultExtensionTarget): Observable<Blob> {
    return this.http.get(vaultExtensionUrl(target), { responseType: 'blob' });
  }

  createPairingCode(): Observable<VaultPairingCode> {
    return this.http.post<VaultPairingCode>(ApiRoutes.VAULT_PAIRING_CODE, null);
  }

  renameDevice(id: string, label: string): Observable<void> {
    return this.http.put<void>(vaultDeviceUrl(id), { label });
  }

  revokeDevice(id: string): Observable<void> {
    return this.http.delete<void>(vaultDeviceUrl(id));
  }

  removeDevice(id: string): Observable<void> {
    return this.http.delete<void>(vaultDeviceRecordUrl(id));
  }

  deleteVault(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.VAULT);
  }
}
