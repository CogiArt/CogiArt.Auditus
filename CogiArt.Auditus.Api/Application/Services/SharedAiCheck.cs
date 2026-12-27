// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Compares the choice with what the other app offers now. A new key of the same provider is taken over. Anything that would change
/// where the content goes, or ends the link, pauses the choice and deletes the key; only the owner starts it again. An other app that
/// cannot be reached changes nothing; only a successful check is dated, and one
/// that is too long ago pauses the choice by <see cref="Domain.Services.SharedAiPauseRules"/> until the next successful one.
/// </summary>
/// <param name="selections">The stored choice</param>
/// <param name="house">Reads the other app</param>
/// <param name="protector">Encrypts and compares the key</param>
/// <param name="clock">Dates a change</param>
public sealed class SharedAiCheck(
    ISharedAiSelectionRepository selections, IHouseAiReader house, ISecretProtector protector, TimeProvider clock)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var choice = await selections.FindAsync(cancellationToken);
        if (choice is null || choice.Pause != SharedAiPause.None)
        {
            return;
        }

        if (await house.PairedLinkIdAsync(cancellationToken) != choice.LinkId)
        {
            await PauseAsync(choice, SharedAiPause.NotPaired, cancellationToken);
            return;
        }

        var read = await house.ReadAsync(cancellationToken);
        SharedAiPause? pause = read.Outcome switch
        {
            HouseAiOutcome.NotPaired => SharedAiPause.NotPaired,
            HouseAiOutcome.Revoked => SharedAiPause.Revoked,
            HouseAiOutcome.NotGranted => SharedAiPause.NotGranted,
            _ => null,
        };
        if (pause is { } ended)
        {
            await PauseAsync(choice, ended, cancellationToken);
            return;
        }

        if (read.Outcome == HouseAiOutcome.Content)
        {
            await CompareAsync(choice, read, cancellationToken);
        }
    }

    private async Task CompareAsync(SharedAiSelection choice, HouseAiRead read, CancellationToken cancellationToken)
    {
        var provider = read.Providers.FirstOrDefault(known => known.ProviderId == choice.ProviderId);
        if (provider is null || (provider.RequiresApiKey && string.IsNullOrWhiteSpace(provider.ApiKey)))
        {
            await PauseAsync(choice, SharedAiPause.ProviderGone, cancellationToken);
            return;
        }

        var model = provider.Models.FirstOrDefault(known => known.ModelId == choice.ModelId);
        if (model is null || model.ApiModelId != choice.ApiModelId || provider.BaseUrl != choice.BaseUrl
            || provider.RequiresApiKey != choice.RequiresApiKey)
        {
            await PauseAsync(choice, SharedAiPause.Changed, cancellationToken);
            return;
        }

        var keyChanged = provider.RequiresApiKey && !Holds(choice.ProtectedApiKey, provider.ApiKey!);
        var changed = keyChanged || provider.ProviderName != choice.ProviderName || model.ModelName != choice.ModelName
            || provider.ApiVersion != choice.ApiVersion;
        var now = clock.GetUtcNow().UtcDateTime;
        choice.ProtectedApiKey = keyChanged ? protector.Protect(provider.ApiKey!) : choice.ProtectedApiKey;
        choice.ProviderName = provider.ProviderName;
        choice.ModelName = model.ModelName;
        choice.ApiVersion = provider.ApiVersion;
        choice.ChangedUtc = changed ? now : choice.ChangedUtc;
        choice.ConfirmedUtc = now;
        await selections.TryUpdateAsync(choice, cancellationToken);
    }

    private async Task PauseAsync(SharedAiSelection choice, SharedAiPause pause, CancellationToken cancellationToken)
    {
        choice.Pause = pause;
        choice.ProtectedApiKey = null;
        choice.ChangedUtc = clock.GetUtcNow().UtcDateTime;
        await selections.TryUpdateAsync(choice, cancellationToken);
    }

    private bool Holds(string? protectedKey, string key)
    {
        if (string.IsNullOrEmpty(protectedKey))
        {
            return false;
        }

        try
        {
            return protector.Unprotect(protectedKey) == key;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return false;
        }
    }
}
