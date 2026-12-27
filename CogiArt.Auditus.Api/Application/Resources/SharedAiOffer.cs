// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>What the other app offers right now. It never holds a key.</summary>
public sealed record SharedAiOffer(
    HouseAiOutcome Outcome, IReadOnlyList<SharedAiOfferProvider> Providers, IReadOnlyList<string> OnlyAtSource);
