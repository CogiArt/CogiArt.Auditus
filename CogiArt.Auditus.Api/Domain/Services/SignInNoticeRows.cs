// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// Which notices of the library are written into the sign-in log, and as what. A notice without an entry has no row of its own: a
/// connected app and the passkeys are logged by their own steps. The row takes the id and the moment of the notice and holds neither its
/// name nor an address or a device.
/// </summary>
public static class SignInNoticeRows
{
    private static readonly FrozenDictionary<OwnerSecurityNoticeKind, SignInEventKind> RowKinds =
        new Dictionary<OwnerSecurityNoticeKind, SignInEventKind>
        {
            [OwnerSecurityNoticeKind.ConnectedToHouse] = SignInEventKind.ConnectedToHouse,
            [OwnerSecurityNoticeKind.AiAddressChanged] = SignInEventKind.HouseAiAddressChanged,
            [OwnerSecurityNoticeKind.HouseCredentialsChanged] = SignInEventKind.HouseCredentialsChanged,
            [OwnerSecurityNoticeKind.HouseUnreachable] = SignInEventKind.HouseUnreachable,
            [OwnerSecurityNoticeKind.HouseReachableAgain] = SignInEventKind.HouseReachableAgain,
            [OwnerSecurityNoticeKind.HouseLinkEnded] = SignInEventKind.HouseLinkEnded,
            [OwnerSecurityNoticeKind.HouseCredentialsNotNamed] = SignInEventKind.HouseCredentialsNotNamed,
        }.ToFrozenDictionary();

    /// <summary>The kinds of the log that stand for a notice (for a query that filters in the database).</summary>
    public static IReadOnlyList<SignInEventKind> Kinds { get; } = [.. RowKinds.Values];

    /// <param name="notice">The notice that is stored</param>
    /// <returns>The row of the log, or null for a kind without one</returns>
    public static SignInEvent? For(OwnerSecurityNotice notice) =>
        RowKinds.TryGetValue(notice.Kind, out var kind)
            ? new SignInEvent
            {
                Id = notice.Id,
                OccurredUtc = notice.OccurredUtc,
                Kind = kind,
                Outcome = SignInEventOutcome.Succeeded,
                DevicePlatform = DevicePlatform.Unknown,
                DeviceBrowser = DeviceBrowser.Other,
            }
            : null;
}
