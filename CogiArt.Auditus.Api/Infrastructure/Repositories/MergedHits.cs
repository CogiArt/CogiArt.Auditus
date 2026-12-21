// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.Repositories;

/// <summary>
/// The hits of a sender block rule that is merged into a broader one.
/// </summary>
/// <param name="Id">The merged rule</param>
/// <param name="HitCount">How many messages it held back</param>
/// <param name="LastHitUtc">When it last held one back; null for never</param>
internal sealed record MergedHits(Guid Id, int HitCount, DateTime? LastHitUtc);
