// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Ends a waiting Telegram sign-in and disposes its connection.
/// </summary>
/// <returns>False when no such sign-in is waiting</returns>
public sealed record CancelTelegramSignInCommand(Guid SignInId) : IRequest<bool>;
