// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Constants;

/// <summary>
/// The anonymous health route for installers and updaters: <see cref="Path"/> (outside <c>/api</c>, GET and HEAD only), the one check
/// <see cref="DatabaseCheckName"/> and the time it may take at most, <see cref="DatabaseTimeoutSeconds"/>.
/// </summary>
public static class HealthEndpoint
{
    public const string Path = "/health";
    public const string DatabaseCheckName = "database";
    public const int DatabaseTimeoutSeconds = 5;
}
