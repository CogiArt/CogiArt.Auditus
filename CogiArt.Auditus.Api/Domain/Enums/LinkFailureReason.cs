// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// Why a link ended without a linked account (design D9, D10): it expired, it was cancelled, the account is a WhatsApp Business
/// account, the account is linked in Auditus already, the network refused it, the helper is outdated, the helper failed, or a re-link
/// reached another account than the one stored.
/// </summary>
public enum LinkFailureReason
{
    Expired = 0,
    Cancelled = 1,
    BusinessAccount = 2,
    AlreadyLinked = 3,
    NetworkRefused = 4,
    Outdated = 5,
    HelperFailed = 6,
    WrongAccount = 7,
}
