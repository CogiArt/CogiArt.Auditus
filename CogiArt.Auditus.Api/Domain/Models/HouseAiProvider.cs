// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>A provider as the other app handed it over, with its key in plain text for as long as the read lasts. Deliberately no
/// record, so no generated string form can print the key.</summary>
public sealed class HouseAiProvider
{
    public required string ProviderId { get; init; }

    public required string ProviderName { get; init; }

    public string? ApiKey { get; init; }

    public string? BaseUrl { get; init; }

    public string? ApiVersion { get; init; }

    public bool RequiresApiKey { get; init; }

    public IReadOnlyList<HouseAiModel> Models { get; init; } = [];

    public override string ToString() => ProviderId;
}
