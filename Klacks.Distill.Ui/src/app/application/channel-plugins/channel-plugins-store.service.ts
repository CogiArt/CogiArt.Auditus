// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one list of installed channel plugins, shared by the card "Kanal-Plugins", the dialog that asks what to add and the accounts
 * card: load reads it again (with the plugin texts in the current UI language), so each user of the list asks for a fresh read when
 * it opens or after a change (a plugin installed, enabled, removed, an account added or removed). enabledPlugins are the plugins a new
 * account can be added for. A newer read cancels an older one; a failure keeps the last list and gives an i18n key.
 * @param plugins - The installed plugins as the API listed them last
 * @param loading - True while the list is read
 * @param answered - True once a read of the list worked
 * @param errorKey - i18n key of the error of the last read; null when it worked
 */
import { computed, DestroyRef, inject, Injectable } from '@angular/core';
import { ChannelPluginSummary } from '../../domain/models/channel-plugins/channel-plugin-summary.interface';
import { DataChannelPluginsService } from '../../infrastructure/api/data-channel-plugins.service';
import { LanguageService } from '../preferences/language.service';
import { LoadedResource } from '../shared/loaded-resource';

@Injectable({ providedIn: 'root' })
export class ChannelPluginsStoreService {
  private readonly api = inject(DataChannelPluginsService);
  private readonly language = inject(LanguageService).language;
  private readonly resource = new LoadedResource<readonly ChannelPluginSummary[]>(
    () => this.api.list(this.language()),
    [],
    inject(DestroyRef),
  );

  readonly plugins = this.resource.value;
  readonly loading = this.resource.loading;
  readonly answered = this.resource.answered;
  readonly errorKey = this.resource.errorKey;
  readonly enabledPlugins = computed(() => this.plugins().filter((plugin) => plugin.enabled));

  load(): void {
    this.resource.load();
  }

  nameOf(pluginId: string | null | undefined): string | null {
    if (!pluginId) return null;
    return this.plugins().find((plugin) => plugin.id === pluginId)?.name ?? null;
  }
}
