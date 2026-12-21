// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts the device authorisation for a new Discourse forum the owner typed. Its string form shows nothing of the input (the forum
/// address is personal data).
/// </summary>
/// <param name="Input">The forum address and the choices for the new account</param>
public sealed record StartDiscourseAuthorisationCommand(DiscourseForumInput Input) : IRequest<DiscourseAuthorisationStart>
{
    private bool PrintMembers(StringBuilder builder) => false;
}
