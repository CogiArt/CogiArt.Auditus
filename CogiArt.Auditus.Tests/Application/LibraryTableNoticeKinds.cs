// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>The notice kinds the library keeps in its own notice table, which Auditus does not have. Auditus has no text for them.</summary>
internal static class LibraryTableNoticeKinds
{
    public static readonly OwnerSecurityNoticeKind[] All =
    [
        OwnerSecurityNoticeKind.ConversationRetentionShortened,
        OwnerSecurityNoticeKind.PasswordChanged,
        OwnerSecurityNoticeKind.AuthenticatorChanged,
        OwnerSecurityNoticeKind.RecoveryCodesRenewed,
        OwnerSecurityNoticeKind.EmergencyLinkCreated,
        OwnerSecurityNoticeKind.EmergencyLinkUsed,
    ];
}
