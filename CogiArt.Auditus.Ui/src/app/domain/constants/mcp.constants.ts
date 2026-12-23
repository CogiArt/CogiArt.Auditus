// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed words of the access for external AI tools (MCP) that stay Auditus': the refusal names of the main switch as the API writes
 * them and the address a tool connects to. The tokens, their limits and their scopes are the token card's of CogiArt.Common.
 */

export const McpRefusalResult = {
  DISABLED_BY_CONFIGURATION: 'DisabledByConfiguration',
  NOT_AVAILABLE_IN_INTERNET_MODE: 'NotAvailableInInternetMode',
} as const;

/**
 * The address a tool connects to, also handed to the token card (KC_MCP_PUBLIC_BASE_URL) instead of the page's origin. It mirrors the
 * setting Urls of the API (the default http://127.0.0.1:5080); the Ui cannot read that setting, so an installation that listens on
 * another port shows a wrong address here. Known limit.
 */
export const MCP_PUBLIC_BASE_URL = 'http://127.0.0.1:5080';
export const MCP_PATH = '/mcp';
export const MCP_ENDPOINT_URL = `${MCP_PUBLIC_BASE_URL}${MCP_PATH}`;
