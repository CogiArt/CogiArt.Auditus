// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Adds a sender block rule the owner typed in on the settings page.
/// </summary>
/// <param name="Input">The sender address or domain, the optional subject phrase and whether the whole domain is meant</param>
public sealed record AddOwnerSenderBlockRuleCommand(SenderBlockOwnerRuleInput Input) : IRequest<SenderBlockWriteResult>;
