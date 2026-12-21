// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>Tells whether the IT locked the AI provider settings.</summary>
/// <param name="options">The section <c>Auditus:Administration</c></param>
public sealed class GetLlmAdministrationQueryHandler(IOptions<AdministrationOptions> options)
    : IRequestHandler<GetLlmAdministrationQuery, LlmAdministrationSummary>
{
    public Task<LlmAdministrationSummary> Handle(GetLlmAdministrationQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new LlmAdministrationSummary(options.Value.ProviderSettingsLocked));
}
