// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// A new channel plugin account.
/// </summary>
/// <param name="Id">The account id</param>
/// <param name="DisplayName">The stored display name</param>
public sealed record PluginAccountCreated(Guid Id, string DisplayName);
