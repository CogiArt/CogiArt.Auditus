// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// A started linking helper, or why none could start.
/// </summary>
/// <param name="Session">The linking helper, or null</param>
/// <param name="Reason">Why no helper could start, or null</param>
public sealed record LinkSessionOpening(ILinkedDeviceLinkSession? Session, HelperUnavailableReason? Reason);
