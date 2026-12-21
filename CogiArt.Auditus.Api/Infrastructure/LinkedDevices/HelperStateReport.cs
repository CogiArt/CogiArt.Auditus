// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Infrastructure.LinkedDevices;

/// <summary>
/// A <c>state</c> line: the state, the end of a temporary ban, and the own account once linked.
/// </summary>
public sealed record HelperStateReport(HelperNetworkState State, DateTime? UntilUtc, LinkedDeviceSelf? Self);
