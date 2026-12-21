// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// What the owner's settings show of the channel vault: whether a browser set a vault password, how many logins are stored (reserved
/// entries without a login do not count), the shown names of the services those logins belong to (sorted, each once) and the paired
/// browsers, newest first, revoked ones included. Nothing in it is secret: a service key is the only plaintext the server keeps of an
/// entry.
/// </summary>
/// <param name="Initialized">True once a vault password was set</param>
/// <param name="EntryCount">How many entries hold a stored login</param>
/// <param name="ServiceNames">The shown names of the services with a stored login</param>
/// <param name="Devices">The paired browsers</param>
public sealed record VaultOverview(bool Initialized, int EntryCount, IReadOnlyList<string> ServiceNames, IReadOnlyList<VaultDeviceSummary> Devices);
