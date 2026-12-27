// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>One read of the other app's AI providers.</summary>
public sealed class HouseAiRead
{
    public required HouseAiOutcome Outcome { get; init; }

    /// <summary>The link the read went over; null without one.</summary>
    public Guid? LinkId { get; init; }

    public IReadOnlyList<HouseAiProvider> Providers { get; init; } = [];

    /// <summary>Names of providers the other app keeps to itself.</summary>
    public IReadOnlyList<string> OnlyAtSource { get; init; } = [];
}
