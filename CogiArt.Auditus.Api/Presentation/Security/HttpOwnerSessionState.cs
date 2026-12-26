// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Common.Api.Hosting;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Reads the restriction of the validated session of the current request (<see cref="OwnerSessionFeature"/>); a request without one,
/// or code that runs outside a request, counts as restricted.
/// </summary>
/// <param name="accessor">Gives the current request</param>
public sealed class HttpOwnerSessionState(IHttpContextAccessor accessor) : IOwnerSessionState
{
    public bool FromElsewhere => accessor.HttpContext is { } context && KcOwnPage.IsElsewhere(context);

    public bool RecoveryRestricted =>
        accessor.HttpContext is not { } context || OwnerSessionFeature.Of(context) is not { RecoveryRestricted: false };
}
