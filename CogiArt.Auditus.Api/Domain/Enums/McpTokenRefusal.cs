// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// Why Auditus refuses a token creation of the library's route on its own: in the internet mode MCP waits for its own sign-in.
/// </summary>
public enum McpTokenRefusal
{
    NotAvailableInInternetMode,
}
