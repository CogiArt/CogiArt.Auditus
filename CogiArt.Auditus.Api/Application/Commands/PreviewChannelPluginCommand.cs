// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Reads a channel plugin package and describes it without storing anything.
/// </summary>
/// <param name="Package">The ZIP bytes</param>
/// <param name="Language">A two-letter language for the texts</param>
public sealed record PreviewChannelPluginCommand(byte[] Package, string? Language) : IRequest<ChannelPluginPreviewOutcome>;
