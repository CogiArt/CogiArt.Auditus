// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Kanal-Plugins": enabling or disabling a plugin and removing it, one action per plugin at a time (a second
 * request for the same plugin is ignored). Each returns whether it worked, the i18n key of a refusal ("no longer installed" for a
 * 404, the recovery-code session for a 403 after its toast, the general text otherwise) and, for a removal refused with 409, the number of
 * accounts the API names, which counts over the number in the list. A 401 gives no text (the sign-in page takes over). Every answer but
 * a 401 reads the shared plugin list again, so the card shows what the API holds. Provided by the card.
 * @param busyIds - Ids of the plugins with an action running
 * @param plugin - The plugin the action is for
 * @param enabled - The new state of the plugin
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { catchError, defer, EMPTY, finalize, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { DataChannelPluginsService } from '../../infrastructure/api/data-channel-plugins.service';
import { statusOf } from '../shared/http-status.helper';
import { ChannelPluginAction } from './channel-plugin-action.interface';
import { accountsInUse } from './channel-plugin-refusal.helper';
import { PLUGIN_DELETE_ERROR_KEYS, PLUGIN_DELETE_IN_USE_KEY, PLUGIN_ENABLED_ERROR_KEYS } from './channel-plugin-text-keys.constants';
import { ChannelPluginsStoreService } from './channel-plugins-store.service';

const DONE: ChannelPluginAction = { done: true, errorKey: null, accounts: null };
const SESSION_ENDED: ChannelPluginAction = { done: false, errorKey: null, accounts: null };

@Injectable()
export class ChannelPluginsPageService {
  private readonly api = inject(DataChannelPluginsService);
  private readonly store = inject(ChannelPluginsStoreService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly busy = signal<ReadonlySet<string>>(new Set());
  private ended = false;

  readonly busyIds = this.busy.asReadonly();

  constructor() {
    this.destroyRef.onDestroy(() => (this.ended = true));
  }

  setEnabled(id: string, enabled: boolean): Observable<ChannelPluginAction> {
    return this.run(id, () => this.api.setEnabled(id, enabled), (error) => this.refused(error, PLUGIN_ENABLED_ERROR_KEYS));
  }

  remove(id: string): Observable<ChannelPluginAction> {
    return this.run(id, () => this.api.remove(id), (error) => this.removeRefused(error));
  }

  private run(id: string, send: () => Observable<void>, refused: (error: unknown) => ChannelPluginAction): Observable<ChannelPluginAction> {
    return defer(() => {
      if (this.busy().has(id)) return EMPTY;
      this.busy.update((ids) => new Set([...ids, id]));
      return send().pipe(
        map(() => DONE),
        catchError((error: unknown) => of(refused(error))),
        tap((action) => {
          if (action.done) this.store.changed();
          if (action !== SESSION_ENDED && !this.ended) this.store.load();
        }),
        finalize(() => this.busy.update((ids) => new Set([...ids].filter((value) => value !== id)))),
      );
    });
  }

  private refused(error: unknown, keys: Readonly<Partial<Record<number, string>>>): ChannelPluginAction {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return SESSION_ENDED;
    return { done: false, errorKey: errorKeyFor(status, keys), accounts: null };
  }

  private removeRefused(error: unknown): ChannelPluginAction {
    if (statusOf(error) !== HttpStatus.CONFLICT) return this.refused(error, PLUGIN_DELETE_ERROR_KEYS);
    return { done: false, errorKey: PLUGIN_DELETE_IN_USE_KEY, accounts: accountsInUse(error) };
  }
}
