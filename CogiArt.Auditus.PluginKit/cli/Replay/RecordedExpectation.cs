// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// What a recording expects of the run: a result (which may be JSON null) or an error code, and optionally the notes.
/// </summary>
/// <param name="Result">The expected result when no error is expected</param>
/// <param name="Error">The expected end code, or null</param>
/// <param name="Notes">The expected <c>ctx.note</c> codes, or null when they are not checked</param>
public sealed record RecordedExpectation(JsonNode? Result, string? Error, IReadOnlyList<string>? Notes);
