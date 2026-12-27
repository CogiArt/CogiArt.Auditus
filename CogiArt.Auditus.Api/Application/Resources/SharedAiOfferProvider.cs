// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <param name="Usable">False when this app's own rules refuse the address</param>
public sealed record SharedAiOfferProvider(
    string ProviderId, string ProviderName, string? Address, bool Usable, IReadOnlyList<SharedAiOfferModel> Models);
