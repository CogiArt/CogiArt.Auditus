// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The fixed security page of a known service, opened instead of the entry page from a Verified mail of one of the confirmed security
/// senders. <paramref name="Url"/> is the https page from the service's own documentation; <paramref name="Senders"/> are the exact,
/// lower-case addresses seen on genuine security mails (empty while no genuine mail confirmed one: then the page is never offered);
/// <paramref name="Source"/> and <paramref name="CheckedOn"/> say where page and senders come from and when they were checked.
/// </summary>
public sealed record KnownServiceSecurityPage(string Url, IReadOnlyList<string> Senders, string Source, DateOnly CheckedOn)
{
    /// <summary>Whether <paramref name="address"/> is exactly one of the confirmed security senders, letter case ignored.</summary>
    public bool IsFrom(string address) => Senders.Contains(address.Trim(), StringComparer.OrdinalIgnoreCase);
}
