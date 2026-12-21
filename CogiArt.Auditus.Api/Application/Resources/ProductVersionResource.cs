// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The answer of <c>GET /api/version</c>.
/// </summary>
/// <param name="Version">The product version, SemVer without build metadata (<c>0.0.0-dev</c> for an unstamped build)</param>
public sealed record ProductVersionResource(string Version);
