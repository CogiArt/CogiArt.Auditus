// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Helpers for specs that touch channel plugins: a summary of an installed plugin with sensible defaults (signed, enabled, one fixed
 * host, a server field and a secret field) and an answer to the open reads of the plugin list, so a spec that is not about plugins
 * can verify that no other request is open.
 * @param change - The fields that differ from the default plugin
 * @param http - The testing backend of the spec
 * @param plugins - The list to answer with (none by default)
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ApiRoutes } from '../domain/constants/api-routes.constants';
import { ChannelPluginSummary } from '../domain/models/channel-plugins/channel-plugin-summary.interface';

const GET = 'GET';

export const pluginOf = (change: Partial<ChannelPluginSummary> = {}): ChannelPluginSummary => ({
  id: 'example.lemmy',
  version: '1.2.0',
  name: 'Lemmy',
  description: 'Mentions and replies from a Lemmy server.',
  author: 'Example Publisher',
  homepage: 'https://example.org/lemmy',
  signed: true,
  enabled: true,
  accounts: 0,
  fields: [
    { key: 'server', type: 'host', label: 'Server', help: null, required: true, maxLength: null },
    { key: 'token', type: 'secret', label: 'Access token', help: 'Create it in the settings of your account.', required: true, maxLength: 200 },
  ],
  access: {
    hosts: ['{server}', 'api.example.org'],
    routes: [
      { name: 'inbox', method: 'GET', host: '{server}', path: '/api/v3/inbox', reason: null },
      { name: 'search', method: 'POST', host: 'api.example.org', path: '/search', reason: 'The service only answers searches over POST.' },
    ],
  },
  ...change,
});

export const pendingPluginReads = (http: HttpTestingController): ReturnType<HttpTestingController['match']> =>
  http.match((request) => request.method === GET && request.url === ApiRoutes.CHANNEL_PLUGINS).filter((request) => !request.cancelled);

export const answerChannelPluginReads = (http: HttpTestingController, plugins: readonly ChannelPluginSummary[] = []): void => {
  pendingPluginReads(http).forEach((request) => request.flush(plugins));
};
