// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.ChannelPlugins;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// A replay recording (format 1, see <c>recording.schema.json</c>): the inputs of one run, the calls it is expected to make with the
/// answers to give, and the expected outcome.
/// </summary>
/// <param name="Description">What the recording shows</param>
/// <param name="Entry">The function to run</param>
/// <param name="Id">The message id of <c>readOne</c></param>
/// <param name="Conversation">The conversation of <c>readOne</c>, or null</param>
/// <param name="Settings">The non-secret field values</param>
/// <param name="Account">The account, or null</param>
/// <param name="State">The state the run starts with, or null</param>
/// <param name="NowUtc">The time of the run</param>
/// <param name="SinceUtc">The earliest time that matters</param>
/// <param name="MaxMessages">The most messages wanted</param>
/// <param name="KeyedOrder">True when the calls may come in any order</param>
/// <param name="Calls">The expected calls</param>
/// <param name="Expect">The expected outcome</param>
public sealed record Recording(
    string Description,
    RecordingEntry Entry,
    string? Id,
    string? Conversation,
    IReadOnlyDictionary<string, string> Settings,
    PluginAccountIdentity? Account,
    string? State,
    DateTime NowUtc,
    DateTime SinceUtc,
    int MaxMessages,
    bool KeyedOrder,
    IReadOnlyList<RecordedCall> Calls,
    RecordedExpectation Expect);
