// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Asks for the proposed mailbox settings of an address; the answer is null when the address is not usable.
/// </summary>
/// <param name="Address">The mail address as typed by the user</param>
public sealed record ProposeMailboxSettingsQuery(string Address) : IRequest<MailboxProposal?>;
