// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Reads whether the Microsoft sign-in is ready and which own application id the owner entered.
/// </summary>
public sealed record GetMicrosoftSignInSettingsQuery : IRequest<MicrosoftSignInSettingsSummary>;
