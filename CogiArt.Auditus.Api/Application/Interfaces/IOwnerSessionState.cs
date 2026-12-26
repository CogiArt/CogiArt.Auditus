// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// The owner session of the current request, as far as the application needs it: whether it is restricted to the recovery way. Fail
/// closed: without a validated session it counts as restricted.
/// </summary>
public interface IOwnerSessionState
{
    /// <summary>True when the request does not come from Auditus' own page while a page of several apps is set up.</summary>
    bool FromElsewhere { get; }

    bool RecoveryRestricted { get; }
}
