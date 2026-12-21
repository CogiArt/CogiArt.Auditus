// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;

/// <summary>
/// An answer that reaches the script: the status (2xx, 403, 404 and every other status the host does not end the run on) and the JSON
/// text of the body when it was JSON within the limits, else null.
/// </summary>
/// <param name="Status">The HTTP status code</param>
/// <param name="Json">The JSON text, or null</param>
internal sealed record PluginHttpReply(int Status, string? Json);
