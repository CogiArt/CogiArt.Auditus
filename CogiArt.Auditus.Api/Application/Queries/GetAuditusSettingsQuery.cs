// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Asks for the effective note language and daily token budget together with today's token use.
/// </summary>
public sealed record GetAuditusSettingsQuery : IRequest<AuditusSettingsSummary>;
