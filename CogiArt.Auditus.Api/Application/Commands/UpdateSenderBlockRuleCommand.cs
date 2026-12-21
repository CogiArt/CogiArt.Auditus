// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Changes the subject phrase of a sender block rule.
/// </summary>
/// <param name="Id">The rule</param>
/// <param name="Input">The new subject phrase</param>
public sealed record UpdateSenderBlockRuleCommand(Guid Id, SenderBlockRuleSubjectInput Input) : IRequest<SenderBlockWriteResult>;
