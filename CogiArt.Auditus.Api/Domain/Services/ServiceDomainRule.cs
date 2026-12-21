// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// Whether a normalised domain (<see cref="MailDomain.Normalize"/>) belongs to a service: it equals a proving domain or ends with "."
/// and a proving domain (design D4). <see cref="Claimed"/> names the first service any From domain belongs to: the mail claims it.
/// </summary>
public static class ServiceDomainRule
{
    private const char Dot = '.';

    public static bool Belongs(string? domain, IReadOnlyList<string> provingDomains) =>
        !string.IsNullOrEmpty(domain)
        && provingDomains.Any(proving =>
            string.Equals(domain, proving, StringComparison.Ordinal) || domain.EndsWith(Dot + proving, StringComparison.Ordinal));

    public static KnownService? Claimed(IReadOnlyList<string?> fromDomains) =>
        KnownServices.All.FirstOrDefault(service => fromDomains.Any(domain => Belongs(domain, service.ProvingDomains)));
}
