// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Adds a sender block rule made from a mail note.
/// </summary>
/// <param name="Input">The note, the optional subject phrase and whether the whole domain is meant</param>
public sealed record AddSenderBlockRuleCommand(SenderBlockRuleInput Input) : IRequest<SenderBlockWriteResult>;
