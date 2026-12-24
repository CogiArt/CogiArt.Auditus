// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builders of the answers of the routes for external AI tools that the specs flush: Auditus' switch, the settings and a token of the
 * token card of CogiArt.Common (with Auditus' scopes), and the answer to the three reads the settings card opens with.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { McpSettings as KcMcpSettings, McpToken } from '@cogiart/common/mcp';
import { ApiRoutes } from '../domain/constants/api-routes.constants';
import { McpSettings } from '../domain/models/mcp/mcp-settings.interface';

const MCP_ROUTES = { settings: '/api/mcp/settings', tokens: '/api/mcp/tokens' } as const;

export const mcpSettingsOf = (change: Partial<McpSettings> = {}): McpSettings => ({ enabled: false, allowedByConfiguration: true, internetMode: false,
  sameMachineOnly: false, ...change });

export const kcMcpSettingsOf = (change: Partial<KcMcpSettings> = {}): KcMcpSettings => ({
  route: '/mcp',
  serverName: 'cogiart-auditus',
  tokenPrefix: 'auditus_mcp_',
  scopes: ['masked', 'unmasked'],
  defaultScope: 'masked',
  tokenLifetimeDays: 90,
  maxActiveTokensPerOwner: 10,
  confirmScopes: ['unmasked'],
  callCountWindowDays: 30,
  ...change,
});

export const mcpTokenOf = (change: Partial<McpToken> = {}): McpToken => ({
  id: 'token-1',
  label: 'Claude Code',
  prefix: 'auditus_mcp_',
  displaySuffix: 'wGwE',
  scope: 'masked',
  state: 'Active',
  createdUtc: '2026-12-01T08:00:00Z',
  expiresUtc: '2027-03-01T08:00:00Z',
  lastUsedUtc: '2026-12-03T09:30:00Z',
  revokedUtc: null,
  callCount: 12,
  ...change,
});

export const answerMcpReads = (
  http: HttpTestingController,
  settings: McpSettings = mcpSettingsOf(),
  tokens: readonly McpToken[] = [],
  tokenSettings: KcMcpSettings = kcMcpSettingsOf(),
): void => {
  const flush = (url: string, body: object): void =>
    http.match({ method: 'GET', url }).filter((request) => !request.cancelled).forEach((request) => request.flush(body));
  flush(ApiRoutes.MCP_ACCESS, settings);
  flush(MCP_ROUTES.settings, tokenSettings);
  flush(MCP_ROUTES.tokens, tokens);
};
