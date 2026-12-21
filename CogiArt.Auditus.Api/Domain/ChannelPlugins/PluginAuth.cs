// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.ChannelPlugins;

/// <summary>
/// How the host puts a secret field into a request (design section 2). The script never sees the value.
/// </summary>
/// <param name="Name">The key of the rule in the manifest's <c>auth</c> map</param>
/// <param name="Type">Bearer, header, basic or body</param>
/// <param name="SecretField">The key of the secret field whose value is used</param>
/// <param name="HeaderName">The header of a header rule, else null</param>
/// <param name="HeaderPrefix">The text put before the value of a header rule, else empty</param>
/// <param name="UserField">The text field holding the user of a basic rule, else null</param>
/// <param name="BodyKey">The JSON key of a body rule, else null</param>
public sealed record PluginAuth(
    string Name, PluginAuthType Type, string SecretField, string? HeaderName, string HeaderPrefix, string? UserField, string? BodyKey);
