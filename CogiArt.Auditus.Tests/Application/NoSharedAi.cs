// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>The state of an installation that uses its own providers.</summary>
internal static class NoSharedAi
{
    public static SharedAiState State() => new(
        Substitute.For<ISharedAiSelectionRepository>(), Substitute.For<IHouseAiReader>(),
        Options.Create(new AdministrationOptions()), TimeProvider.System);
}
