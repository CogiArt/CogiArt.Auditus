// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts the MiAuth authorisation that renews the token of a stored Misskey account, on its stored host.
/// </summary>
/// <param name="AccountId">Id of the Misskey account</param>
public sealed record StartMisskeyRenewalCommand(Guid AccountId) : IRequest<MisskeyAuthorisationStart>;
