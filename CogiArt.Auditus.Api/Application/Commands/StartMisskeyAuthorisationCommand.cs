// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts the MiAuth authorisation for a new Misskey server the owner typed. Its string form shows nothing of the input (the server
/// address is personal data).
/// </summary>
/// <param name="Input">The server address and the choices for the new account</param>
public sealed record StartMisskeyAuthorisationCommand(MisskeyServerInput Input) : IRequest<MisskeyAuthorisationStart>
{
    private bool PrintMembers(StringBuilder builder) => false;
}
