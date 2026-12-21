// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the channel plugins: the list of installed plugins (texts in the given UI language), the preview of a package
 * (the raw ZIP bytes as the body, nothing is stored), the install or update of exactly the previewed bytes (named by their SHA-256),
 * enabling or disabling a plugin and removing it. No retry: a write is sent once.
 * @param language - The UI language the plugin texts are wanted in
 * @param zip - The package file exactly as the owner chose it
 * @param sha256 - The SHA-256 the preview answered for these bytes
 * @param installedSha256 - The SHA-256 of the installed package the preview compared with; left out when none was installed
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, channelPluginEnabledUrl, channelPluginUrl } from '../../domain/constants/api-routes.constants';
import {
  PLUGIN_INSTALLED_SHA256_PARAMETER,
  PLUGIN_LANGUAGE_PARAMETER,
  PLUGIN_PACKAGE_MEDIA_TYPE,
  PLUGIN_SHA256_PARAMETER,
} from '../../domain/constants/channel-plugins.constants';
import { ChannelPluginInstalled } from '../../domain/models/channel-plugins/channel-plugin-installed.interface';
import { ChannelPluginPreview } from '../../domain/models/channel-plugins/channel-plugin-preview.interface';
import { ChannelPluginSummary } from '../../domain/models/channel-plugins/channel-plugin-summary.interface';
import { SetChannelPluginEnabledRequest } from '../../domain/models/channel-plugins/set-channel-plugin-enabled-request.interface';

const CONTENT_TYPE = 'Content-Type';

@Injectable({ providedIn: 'root' })
export class DataChannelPluginsService {
  private readonly http = inject(HttpClient);

  list(language: string): Observable<readonly ChannelPluginSummary[]> {
    return this.http.get<readonly ChannelPluginSummary[]>(ApiRoutes.CHANNEL_PLUGINS, {
      params: new HttpParams().set(PLUGIN_LANGUAGE_PARAMETER, language),
    });
  }

  preview(zip: Blob, language: string): Observable<ChannelPluginPreview> {
    return this.http.post<ChannelPluginPreview>(ApiRoutes.CHANNEL_PLUGINS_PREVIEW, zip, {
      headers: { [CONTENT_TYPE]: PLUGIN_PACKAGE_MEDIA_TYPE },
      params: new HttpParams().set(PLUGIN_LANGUAGE_PARAMETER, language),
    });
  }

  install(zip: Blob, sha256: string, installedSha256: string | null): Observable<ChannelPluginInstalled> {
    const params = new HttpParams().set(PLUGIN_SHA256_PARAMETER, sha256);
    return this.http.post<ChannelPluginInstalled>(ApiRoutes.CHANNEL_PLUGINS, zip, {
      headers: { [CONTENT_TYPE]: PLUGIN_PACKAGE_MEDIA_TYPE },
      params: installedSha256 === null ? params : params.set(PLUGIN_INSTALLED_SHA256_PARAMETER, installedSha256),
    });
  }

  setEnabled(id: string, enabled: boolean): Observable<void> {
    const body: SetChannelPluginEnabledRequest = { enabled };
    return this.http.put<void>(channelPluginEnabledUrl(id), body);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(channelPluginUrl(id));
  }
}
