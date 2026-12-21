// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The answer to a reservation of a vault entry: how it ended and, only when the entry was reserved, its server-assigned id.
/// </summary>
/// <param name="Result">The kind of outcome</param>
/// <param name="EntryId">The id of the reserved entry, only when reserved</param>
public sealed record ReserveVaultEntryOutcome(ReserveVaultEntryResult Result, Guid? EntryId);
