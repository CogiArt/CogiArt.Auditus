// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// One <c>ctx.call(route, { path, query, body })</c> of a script, as a snapshot of plain values taken before anything is checked.
/// </summary>
/// <param name="Route">The route name</param>
/// <param name="Path">The path placeholder values by name</param>
/// <param name="Query">The query values by key, in the order given</param>
/// <param name="Body">The body values by key, in the order given</param>
internal sealed record PluginCall(
    string Route,
    IReadOnlyList<KeyValuePair<string, string>> Path,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    IReadOnlyList<KeyValuePair<string, JsonElement>> Body);
