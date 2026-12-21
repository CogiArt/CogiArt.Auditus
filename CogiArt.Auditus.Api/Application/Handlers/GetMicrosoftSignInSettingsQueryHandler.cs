// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Answers whether a usable Microsoft application id applies at the moment and which own id the owner entered.
/// </summary>
/// <param name="options">The effective settings of the Microsoft sign-in</param>
/// <param name="own">The own id entered in the browser, if any</param>
public sealed class GetMicrosoftSignInSettingsQueryHandler(IOptions<MicrosoftSignInOptions> options, MicrosoftSignInOverride own)
    : IRequestHandler<GetMicrosoftSignInSettingsQuery, MicrosoftSignInSettingsSummary>
{
    public Task<MicrosoftSignInSettingsSummary> Handle(GetMicrosoftSignInSettingsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new MicrosoftSignInSettingsSummary(options.Value.IsConfigured, own.ClientId));
}
