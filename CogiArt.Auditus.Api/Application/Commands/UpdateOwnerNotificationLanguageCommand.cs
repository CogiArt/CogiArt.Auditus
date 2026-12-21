// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Changes only the language of the owner's notification messages. Answers whether it was stored (false: not an allowed language).
/// </summary>
/// <param name="Input">The new message language; its string form names the type only</param>
public sealed record UpdateOwnerNotificationLanguageCommand(OwnerNotificationLanguageInput Input) : IRequest<bool>;
