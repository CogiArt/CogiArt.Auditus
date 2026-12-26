// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The 200 answer of a link start: the id to poll and when the link ends at the latest.
/// </summary>
/// <param name="LinkId">The link to poll with <c>POST /api/linked-device-links/{linkId}</c></param>
/// <param name="ExpiresUtc">When the link ends at the latest</param>
public sealed record StartedLink(Guid LinkId, DateTime ExpiresUtc);
