// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// A pipeline starter whose pass is always already running, so a fetch never starts.
/// </summary>
internal sealed class BusyPipelineStarter : IPipelineBackgroundStarter
{
    public bool TryStart() => false;
}
