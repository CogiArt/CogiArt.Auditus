// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.PluginKit.Cli.Live;

/// <summary>
/// What a person gave for a live run. The values of secret fields are not here; they come from the environment or a hidden prompt.
/// </summary>
/// <param name="Mode">The function to call</param>
/// <param name="Settings">The non-secret field values</param>
/// <param name="State">The state to start from, or null</param>
/// <param name="SinceUtc">The earliest message time that matters</param>
/// <param name="MaxMessages">The most messages wanted</param>
/// <param name="Id">The message id for <c>readOne</c></param>
/// <param name="Conversation">The conversation for <c>readOne</c>, or null</param>
/// <param name="AccountId">The account id to use instead of running <c>check</c> first, or null</param>
/// <param name="AccountName">The account name that goes with <paramref name="AccountId"/></param>
public sealed record LiveOptions(
    LiveMode Mode,
    IReadOnlyDictionary<string, string> Settings,
    string? State,
    DateTime SinceUtc,
    int MaxMessages,
    string? Id,
    string? Conversation,
    string? AccountId,
    string? AccountName);
