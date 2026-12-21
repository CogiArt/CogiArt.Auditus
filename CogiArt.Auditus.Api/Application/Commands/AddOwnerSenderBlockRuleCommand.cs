// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Adds a sender block rule the owner typed in on the settings page.
/// </summary>
/// <param name="Input">The sender address or domain, the optional subject phrase and whether the whole domain is meant</param>
public sealed record AddOwnerSenderBlockRuleCommand(SenderBlockOwnerRuleInput Input) : IRequest<SenderBlockWriteResult>;
