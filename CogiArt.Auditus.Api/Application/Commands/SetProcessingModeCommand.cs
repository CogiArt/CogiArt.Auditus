// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Sets the processing mode of a chat account.
/// </summary>
/// <param name="AccountId">The chat account</param>
/// <param name="Mode">The new mode</param>
/// <param name="NotifyPreviewEnabled">The new preview switch; null keeps the stored one</param>
/// <param name="IncludeBotMessages">Whether messages from bots and apps are read; null keeps the stored switch</param>
public sealed record SetProcessingModeCommand(
    Guid AccountId, SourceProcessingMode Mode, bool? NotifyPreviewEnabled, bool? IncludeBotMessages = null)
    : IRequest<SetProcessingModeResult>;
