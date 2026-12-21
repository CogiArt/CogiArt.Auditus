// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mail;
using CogiArt.Auditus.Tests.Domain;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// The two shipped provider rows (Hostpoint, Hotmail) against raw header sets in the form the check of 2026-12-13 saw, parsed by
/// MimeKit as the mailbox reader does: a genuine field on top gives Verified, a dmarc=fail on top gives Failed (Hotmail only with
/// compauth reason 000), a forged line in the provider's form that survived below the real one gives no verdict, Microsoft's renamed
/// <c>Authentication-Results-Original</c> is no field at all, the version after <c>mx.microsoft.com</c> is not part of the id, the
/// forwarding headers seen on normally delivered Hostpoint mail change nothing, and any other account domain on the same host finds
/// no row. The lines are written after the check's notes; none is copied from a real mailbox.
/// </summary>
[TestFixture]
public class ShippedProviderRowsHeaderTests
{
    private const string HostpointAccount = "owner@klacks-software.ch";
    private const string HotmailAccount = "owner@hotmail.com";
    private const string HostpointHost = "imap.mail.hostpoint.ch";
    private const string MicrosoftHost = "outlook.office365.com";

    [Test]
    public void The_version_after_the_microsoft_id_is_not_part_of_the_authserv_id()
    {
        var facts = Read(Mail("Facebook <security@facebookmail.com>", HotmailPass("facebookmail.com")));

        var field = facts.Fields.Single();
        field.Parsed.ShouldBeTrue();
        field.AuthServId.ShouldBe(TrustedVerdictProviders.MicrosoftAuthServId);
        field.Methods.Select(method => method.Method).ShouldBe(["spf", "dmarc", "dkim", "compauth"]);
    }

    [TestCase("Instagram <no-reply@mail.instagram.com>", "mail.instagram.com", KnownServices.InstagramKey)]
    [TestCase("Facebook <security@facebookmail.com>", "facebookmail.com", KnownServices.FacebookKey)]
    [TestCase("Meta <noreply@account.meta.com>", "account.meta.com", KnownServices.MetaKey)]
    public void A_genuine_hostpoint_mail_is_verified(string from, string domain, string key)
    {
        Decide(HostpointHost, HostpointAccount, Mail(from, HostpointPass(domain))).ShouldBe(ServiceVerdict.Verified(key));
    }

    [Test]
    public void The_forwarding_headers_of_normal_hostpoint_delivery_do_not_withhold_the_verdict()
    {
        var lines = Mail(
            "Instagram <no-reply@mail.instagram.com>",
            HostpointPass("mail.instagram.com"),
            ["X-Forwarded-Original-Recipient: owner@klacks-software.ch", "X-Original-To: owner@klacks-software.ch"]);

        Decide(HostpointHost, HostpointAccount, lines).ShouldBe(ServiceVerdict.Verified(KnownServices.InstagramKey));
    }

    [Test]
    public void A_forged_hostpoint_mail_whose_forged_line_was_stripped_is_failed()
    {
        Decide(HostpointHost, HostpointAccount, Mail("Facebook <security@facebookmail.com>", HostpointFail("facebookmail.com")))
            .ShouldBe(ServiceVerdict.Failed(KnownServices.FacebookKey));
    }

    [Test]
    public void A_forged_hostpoint_line_that_survived_below_the_real_one_gives_no_verdict()
    {
        var lines = Mail("Facebook <security@facebookmail.com>", HostpointFail("facebookmail.com"), HostpointPass("facebookmail.com"));

        Decide(HostpointHost, HostpointAccount, lines).ShouldBe(ServiceVerdict.Unverified);
    }

    [Test]
    public void A_forged_hostpoint_line_alone_on_an_account_of_another_domain_gives_no_verdict()
    {
        var lines = Mail("Facebook <security@facebookmail.com>", HostpointPass("facebookmail.com"));

        Decide(HostpointHost, "someone@customer.example", lines).ShouldBe(ServiceVerdict.Unverified);
    }

    [TestCase("Instagram <no-reply@mail.instagram.com>", "mail.instagram.com", KnownServices.InstagramKey)]
    [TestCase("Facebook <security@facebookmail.com>", "facebookmail.com", KnownServices.FacebookKey)]
    public void A_genuine_hotmail_mail_is_verified(string from, string domain, string key)
    {
        Decide(MicrosoftHost, HotmailAccount, Mail(from, HotmailPass(domain))).ShouldBe(ServiceVerdict.Verified(key));
    }

    [Test]
    public void A_forged_line_microsoft_renamed_is_no_field_and_the_real_fail_on_top_decides()
    {
        var lines = Mail(
            "Facebook <security@facebookmail.com>",
            HotmailFail("facebookmail.com", "000"),
            [.. HotmailPass("facebookmail.com").Select((line, index) => index == 0 ? line.Replace("Authentication-Results:", "Authentication-Results-Original:", StringComparison.Ordinal) : line)]);

        Read(lines).Fields.Count.ShouldBe(1);
        Decide(MicrosoftHost, HotmailAccount, lines).ShouldBe(ServiceVerdict.Failed(KnownServices.FacebookKey));
    }

    [TestCase("108")]
    [TestCase("130")]
    public void A_hotmail_dmarc_fail_with_another_compauth_reason_gives_no_verdict(string reason)
    {
        Decide(MicrosoftHost, HotmailAccount, Mail("Facebook <security@facebookmail.com>", HotmailFail("facebookmail.com", reason)))
            .ShouldBe(ServiceVerdict.Unverified);
    }

    [Test]
    public void A_forged_microsoft_line_that_was_not_renamed_below_the_real_one_gives_no_verdict()
    {
        var lines = Mail("Facebook <security@facebookmail.com>", HotmailFail("facebookmail.com", "000"), HotmailPass("facebookmail.com"));

        Decide(MicrosoftHost, HotmailAccount, lines).ShouldBe(ServiceVerdict.Unverified);
    }

    [Test]
    public void The_id_less_microsoft_form_is_not_the_hotmail_row_form()
    {
        Decide(MicrosoftHost, HotmailAccount, Mail("GitHub <notifications@github.com>", AuthenticityFixtures.MicrosoftPass))
            .ShouldBe(ServiceVerdict.Unverified);
    }

    [TestCase("owner@outlook.com")]
    [TestCase("owner@company.example")]
    public void A_hotmail_style_mail_on_another_account_domain_of_the_host_gives_no_verdict(string account)
    {
        Decide(MicrosoftHost, account, Mail("Facebook <security@facebookmail.com>", HotmailPass("facebookmail.com")))
            .ShouldBe(ServiceVerdict.Unverified);
    }

    [Test]
    public void Any_arc_set_withholds_the_verdict_because_neither_row_has_an_own_one()
    {
        var lines = Mail(
            "Facebook <security@facebookmail.com>",
            HotmailPass("facebookmail.com"),
            ["ARC-Authentication-Results: i=1; mx.microsoft.com 1; spf=pass smtp.mailfrom=facebookmail.com; dkim=pass header.d=facebookmail.com"]);

        Decide(MicrosoftHost, HotmailAccount, lines).ShouldBe(ServiceVerdict.Unverified);
    }

    private static ServiceVerdict Decide(string host, string account, IEnumerable<string> lines) =>
        ServiceAuthenticityRule.Decide(TrustedVerdictProviders.Find(TrustedVerdictProviders.All, host, account), Read(lines));

    private static MailAuthenticationFacts Read(IEnumerable<string> lines) => MailAuthenticationFactsReader.Read(RawMail.Load(lines).Headers);

    private static string[] Mail(string from, params string[][] blocks) => AuthenticityFixtures.Mail(from, blocks);

    private static string[] HostpointPass(string domain) =>
    [
        "Authentication-Results: mxin-hosts.mail.hostpoint.ch;",
        $"\tdkim=pass (2048-bit key; unprotected) header.d={domain} header.i=@{domain} header.b=\"AbCdEf12\";",
        $"\tspf=pass smtp.mailfrom={domain};",
        $"\tdmarc=pass (p=reject dis=none) header.from={domain}",
    ];

    private static string[] HostpointFail(string domain) =>
    [
        "Authentication-Results: mxin-hosts.mail.hostpoint.ch;",
        "\tdkim=none;",
        "\tspf=fail smtp.mailfrom=gmx.example;",
        $"\tdmarc=fail (p=reject dis=none) header.from={domain}",
    ];

    private static string[] HotmailPass(string domain) =>
    [
        "Authentication-Results: mx.microsoft.com 1; spf=pass (sender ip is 192.0.2.10)",
        $" smtp.mailfrom={domain}; dmarc=pass action=none header.from={domain};",
        $" dkim=pass (signature was verified) header.d={domain}; compauth=pass reason=100",
    ];

    private static string[] HotmailFail(string domain, string reason) =>
    [
        "Authentication-Results: mx.microsoft.com 1; spf=fail (sender ip is 198.51.100.7)",
        $" smtp.mailfrom=gmx.example; dmarc=fail action=oreject header.from={domain};",
        $" dkim=none (message not signed) header.d=none; compauth=fail reason={reason}",
    ];
}
