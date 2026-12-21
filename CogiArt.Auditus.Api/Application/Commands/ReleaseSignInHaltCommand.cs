// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Releases exactly one more connection test of a mailbox whose sign-in is halted after three rejected passwords.
/// </summary>
/// <param name="AccountId">The mailbox the owner releases</param>
public sealed record ReleaseSignInHaltCommand(Guid AccountId) : IRequest<ReleaseSignInHaltResult>;
