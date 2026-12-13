// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the display preferences of the installation's owner; both values are null while none were stored. The owner is the one owner
/// of the installation (<see cref="SingleRowIds.OwnerAccount"/>); with several members the id must come from the session instead.
/// </summary>
/// <param name="preferences">Reads the stored row</param>
public sealed class GetOwnerPreferencesQueryHandler(IOwnerPreferenceRepository preferences)
    : IRequestHandler<GetOwnerPreferencesQuery, OwnerPreferencesSummary>
{
    public async Task<OwnerPreferencesSummary> Handle(GetOwnerPreferencesQuery request, CancellationToken cancellationToken)
    {
        var stored = await preferences.FindAsync(SingleRowIds.OwnerAccount, cancellationToken);
        return new OwnerPreferencesSummary(stored?.Theme, stored?.UiLanguage);
    }
}
