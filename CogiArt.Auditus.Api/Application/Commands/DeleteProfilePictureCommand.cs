// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Removes the owner's profile picture; nothing happens when none is stored.
/// </summary>
public sealed record DeleteProfilePictureCommand : IRequest;
