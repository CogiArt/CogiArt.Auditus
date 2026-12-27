// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>Reads the choice together with why it is not used now.</summary>
/// <param name="selections">The stored choice</param>
/// <param name="house">The link to the other app</param>
/// <param name="administration">The IT lock</param>
/// <param name="clock">Ages the last successful check</param>
public sealed class SharedAiState(
    ISharedAiSelectionRepository selections, IHouseAiReader house, IOptions<AdministrationOptions> administration, TimeProvider clock)
{
    /// <returns>Null while the own providers are used</returns>
    public async Task<(SharedAiSelection Choice, SharedAiPause Pause)?> ReadAsync(CancellationToken cancellationToken)
    {
        if (await selections.FindAsync(cancellationToken) is not { } choice)
        {
            return null;
        }

        var linkId = await house.PairedLinkIdAsync(cancellationToken);
        return (choice, SharedAiPauseRules.Effective(
            choice, administration.Value.ProviderSettingsLocked, linkId, clock.GetUtcNow().UtcDateTime));
    }
}
