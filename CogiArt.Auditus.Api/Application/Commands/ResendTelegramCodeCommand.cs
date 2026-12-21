// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Asks Telegram for a new login code of a waiting sign-in.
/// </summary>
public sealed record ResendTelegramCodeCommand(Guid SignInId) : IRequest<ResendTelegramCodeOutcome>;
