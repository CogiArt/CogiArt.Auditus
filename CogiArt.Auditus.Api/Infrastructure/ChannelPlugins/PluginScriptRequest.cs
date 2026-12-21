// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// Which exported function one run calls, with what the host puts into <c>ctx</c> and the arguments of <c>readOne</c>.
/// </summary>
/// <param name="Function">check, read or readOne</param>
/// <param name="State">The stored state, or null</param>
/// <param name="SinceUtc">The oldest wanted message time, Kind Utc</param>
/// <param name="NowUtc">The time of the run, Kind Utc</param>
/// <param name="MaxMessages">The most messages wanted</param>
/// <param name="Id">The message id of readOne, else null</param>
/// <param name="Conversation">The conversation of readOne, or null</param>
internal sealed record PluginScriptRequest(
    PluginScriptFunction Function, string? State, DateTime SinceUtc, DateTime NowUtc, int MaxMessages, string? Id = null,
    string? Conversation = null);
