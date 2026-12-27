// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Whether the owner has a model: while a model of the other app is chosen, that choice alone counts and only while it is not paused;
/// else an own default model.
/// </summary>
public static class AiModelPresence
{
    /// <param name="settings">The own providers and models</param>
    /// <param name="selections">The choice of the other app's model</param>
    /// <param name="cancellationToken">Cancels the reads</param>
    public static async Task<bool> HasModelAsync(
        ILlmSettingsRepository settings, ISharedAiSelectionRepository selections, CancellationToken cancellationToken) =>
        await selections.FindAsync(cancellationToken) is { } choice
            ? choice.Pause == SharedAiPause.None
            : await settings.FindDefaultModelAsync(cancellationToken) is not null;
}
