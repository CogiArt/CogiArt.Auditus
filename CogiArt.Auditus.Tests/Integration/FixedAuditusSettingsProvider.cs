// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;

namespace CogiArt.Auditus.Tests.Integration;

internal sealed class FixedAuditusSettingsProvider(EffectiveAuditusSettings settings) : IAuditusSettingsProvider
{
    public Task<EffectiveAuditusSettings> GetAsync(CancellationToken cancellationToken) => Task.FromResult(settings);
}
