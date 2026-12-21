// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The provider rows whose verdict Auditus trusts (design D2/D3). Exactly the two rows admitted by the header check and forged-header
/// self-test of 2026-12-13 ship (Hostpoint for klacks-software.ch, Microsoft for hotmail.com); the first test changes only together
/// with a row admitted by such a check. Every row's host is a host Auditus itself proposes or uses, every shipped row names the account domains its check covered (one host serves
/// consumer and company accounts), every absent header and account domain is written in lower case, and a row is found by the account's host, case-insensitively and exactly, and its address domain.
/// </summary>
[TestFixture]
public class TrustedVerdictProvidersGuardTests
{
    [Test]
    public void Only_the_rows_admitted_by_their_supervised_check_ship()
    {
        TrustedVerdictProviders.All.Select(Shape).ToList().ShouldBe(
        [
            "imap.mail.hostpoint.ch|mxin-hosts.mail.hostpoint.ch|||Header check + forged-header self-test 2026-12-13|klacks-software.ch|",
            "outlook.office365.com|mx.microsoft.com||000|Header check + forged-header self-test 2026-12-13|hotmail.com|",
        ]);
    }

    [TestCase("imap.mail.hostpoint.ch", "owner@klacks-software.ch", "mxin-hosts.mail.hostpoint.ch")]
    [TestCase("imap.mail.hostpoint.ch", "Owner@Klacks-Software.CH", "mxin-hosts.mail.hostpoint.ch")]
    [TestCase("imap.mail.hostpoint.ch", "someone@customer.example", null)]
    [TestCase("imap.mail.hostpoint.ch", "owner@klacks-software.ch.evil.example", null)]
    [TestCase("imap.mail.hostpoint.ch", "owner@mail.klacks-software.ch", null)]
    [TestCase("imap.mail.hostpoint.ch", "owner@xklacks-software.ch", null)]
    [TestCase("outlook.office365.com", "me@hotmail.com", "mx.microsoft.com")]
    [TestCase("outlook.office365.com", "me@outlook.com", null)]
    [TestCase("outlook.office365.com", "me@hotmail.ch", null)]
    [TestCase("outlook.office365.com", "me@company.example", null)]
    [TestCase("outlook.office365.com", "me@hotmail.com.evil.example", null)]
    [TestCase("imap.gmail.com", "me@hotmail.com", null)]
    public void A_shipped_row_applies_only_to_the_checked_account_domain(string host, string address, string? authServId)
    {
        TrustedVerdictProviders.Find(TrustedVerdictProviders.All, host, address)?.AuthServId.ShouldBe(authServId);
        (TrustedVerdictProviders.Find(TrustedVerdictProviders.All, host, address) is null).ShouldBe(authServId is null);
    }

    [Test]
    public void Every_row_names_a_known_host_its_check_and_no_host_twice()
    {
        var knownHosts = KnownMailProviders.All.Select(provider => provider.ImapHost)
            .Concat(KnownMailExchangers.All.Select(exchanger => exchanger.ImapHost).OfType<string>())
            .Append(MicrosoftMailboxDefaults.ImapHost)
            .ToHashSet(StringComparer.Ordinal);

        TrustedVerdictProviders.All.ShouldAllBe(row => knownHosts.Contains(row.ImapHost) && !string.IsNullOrWhiteSpace(row.AdmittedBy));
        TrustedVerdictProviders.All.ShouldAllBe(row => row.AccountDomains != null && row.AccountDomains.Count > 0);
        TrustedVerdictProviders.All.Select(row => row.ImapHost).ShouldBeUnique();
    }

    [Test]
    public void Every_absent_header_and_account_domain_of_a_row_is_lower_case()
    {
        var entries = TrustedVerdictProviders.All
            .SelectMany(row => (row.AbsentHeaders ?? []).Concat(row.AccountDomains ?? []))
            .ToList();

        entries.ShouldAllBe(entry => entry == entry.ToLowerInvariant());
    }

    [Test]
    public void A_row_is_found_by_the_exact_host_in_any_case()
    {
        var gmail = new TrustedVerdictProvider("imap.gmail.com", "mx.google.com", "mx.google.com", null, "test");

        TrustedVerdictProviders.Find([gmail], " IMAP.Gmail.com ").ShouldBe(gmail);
        TrustedVerdictProviders.Find([gmail], "imap.gmail.com.evil.example").ShouldBeNull();
        TrustedVerdictProviders.Find([gmail], null).ShouldBeNull();
        TrustedVerdictProviders.Find([], "imap.gmail.com").ShouldBeNull();
    }

    [Test]
    public void A_row_limited_to_consumer_domains_is_not_found_for_a_company_account_on_the_same_host()
    {
        var consumer = new TrustedVerdictProvider(
            "outlook.office365.com", null, "mx.microsoft.com", "000", "test", AccountDomains: ["outlook.com", "hotmail.com"]);

        TrustedVerdictProviders.Find([consumer], "outlook.office365.com", "Me@Hotmail.com").ShouldBe(consumer);
        TrustedVerdictProviders.Find([consumer], "outlook.office365.com", "me@company.example").ShouldBeNull();
        TrustedVerdictProviders.Find([consumer], "outlook.office365.com", null).ShouldBeNull();
        TrustedVerdictProviders.Find([consumer], "outlook.office365.com", "no-address").ShouldBeNull();
    }

    private static string Shape(TrustedVerdictProvider row) => string.Join(
        '|', row.ImapHost, row.AuthServId, row.OwnArcAuthServId, row.FailRequiresCompAuthFailReason, row.AdmittedBy,
        string.Join(',', row.AccountDomains ?? []), string.Join(',', row.AbsentHeaders ?? []));
}
