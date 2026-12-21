// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Auditus.PluginKit.Cli.Replay;

/// <summary>
/// One route call a recording expects, with the answer to give.
/// </summary>
/// <param name="Route">The route name</param>
/// <param name="Path">The placeholder values as text</param>
/// <param name="Query">The query values as text</param>
/// <param name="Body">The JSON body of a POST, or null</param>
/// <param name="Status">The HTTP status of the answer</param>
/// <param name="Json">The JSON body of the answer; null for an empty or non-JSON body</param>
public sealed record RecordedCall(
    string Route, IReadOnlyDictionary<string, string> Path, IReadOnlyDictionary<string, string> Query, JsonNode? Body, int Status, JsonNode? Json);
