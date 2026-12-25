// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The origin <c>GET /api/session</c> names for a session, in the values of the CogiArt library; only the one the pages have to know is
/// named.
/// </summary>
public static class SessionOrigins
{
    public const string EmergencyLink = "EmergencyLink";

    /// <param name="method">The method the session was opened with; null without a session</param>
    public static string? Of(OwnerAuthMethod? method) => method == OwnerAuthMethod.EmergencyLink ? EmergencyLink : null;
}
