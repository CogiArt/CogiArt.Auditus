// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Mail;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

/// <summary>
/// Every fact of the service table carries a source and a date no older than twelve months (design D10): a DMARC policy or a sender
/// address is a dated copy, and this test makes a review re-check it instead of trusting it forever. It fails on purpose when a date
/// gets old; the fix is to check the fact again and update the date and source, never to widen the window.
/// </summary>
[TestFixture]
public class KnownServicesGuardTests
{
    private const int MaxFactAgeMonths = 12;
    private const string DnsRecordPrefix = "DNS TXT _dmarc.";
    private const string SenderLocalPart = "someone";

    [Test]
    public void Every_service_fact_has_a_source_and_a_fresh_date()
    {
        var oldest = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime).AddMonths(-MaxFactAgeMonths);

        KnownServices.All.ShouldNotBeEmpty();
        foreach (var service in KnownServices.All)
        {
            service.ProvingDomains.ShouldNotBeEmpty();
            service.NotificationSendersSource.ShouldNotBeNullOrWhiteSpace();
            service.NotificationSendersCheckedOn.ShouldBeGreaterThanOrEqualTo(oldest);
            foreach (var policy in service.EnforcingPolicies)
            {
                policy.Source.ShouldNotBeNullOrWhiteSpace();
                policy.CheckedOn.ShouldBeGreaterThanOrEqualTo(oldest);
                ServiceDomainRule.Belongs(policy.Domain, service.ProvingDomains).ShouldBeTrue();
            }
        }
    }

    [Test]
    public void No_proving_domain_belongs_to_two_services()
    {
        foreach (var service in KnownServices.All)
        {
            foreach (var other in KnownServices.All.Where(candidate => candidate.Key != service.Key))
            {
                foreach (var domain in service.ProvingDomains)
                {
                    ServiceDomainRule.Belongs(domain, other.ProvingDomains).ShouldBeFalse($"{domain} of {service.Key} belongs to {other.Key}");
                }
            }
        }
    }

    [Test]
    public void Every_sender_platform_domain_belongs_to_the_service_of_that_platform()
    {
        foreach (var (domain, platform) in SourceAccountKinds.MailSenderDomains)
        {
            var claimed = ServiceDomainRule.Claimed([domain]);

            claimed.ShouldNotBeNull($"{domain} claims no service");
            claimed.DisplayName.ShouldBe(platform.ToString());
        }
    }

    [Test]
    public void Every_proving_domain_of_a_service_with_a_platform_name_is_detected_as_that_platform()
    {
        var checkedServices = 0;
        foreach (var service in KnownServices.All)
        {
            if (!Enum.TryParse<MessagePlatform>(service.DisplayName, ignoreCase: false, out var platform))
            {
                continue;
            }

            checkedServices++;
            foreach (var domain in service.ProvingDomains)
            {
                PlatformDetector.Detect($"{SenderLocalPart}@{domain}").ShouldBe(platform, $"{domain} of {service.Key}");
            }
        }

        checkedServices.ShouldBeGreaterThan(0);
    }

    [Test]
    public void Every_service_policy_copy_names_its_raw_record()
    {
        foreach (var policy in KnownServices.All.SelectMany(service => service.EnforcingPolicies))
        {
            policy.Source.ShouldStartWith(DnsRecordPrefix + policy.Domain);
        }
    }

    [Test]
    public void Every_entry_url_is_an_absolute_https_page_without_userinfo_query_or_fragment()
    {
        foreach (var service in KnownServices.All)
        {
            Uri.TryCreate(service.EntryUrl, UriKind.Absolute, out var uri).ShouldBeTrue($"{service.Key}: {service.EntryUrl}");
            uri!.Scheme.ShouldBe(Uri.UriSchemeHttps, service.Key);
            uri.UserInfo.ShouldBeEmpty(service.Key);
            uri.Query.ShouldBeEmpty(service.Key);
            uri.Fragment.ShouldBeEmpty(service.Key);
            uri.IsDefaultPort.ShouldBeTrue(service.Key);
            uri.Host.ShouldNotBeNullOrWhiteSpace(service.Key);
        }
    }

    [Test]
    public void Every_security_page_is_a_fresh_https_page_and_every_security_sender_a_lower_case_address_of_the_service()
    {
        var oldest = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime).AddMonths(-MaxFactAgeMonths);

        foreach (var service in KnownServices.All.Where(candidate => candidate.SecurityPage is not null))
        {
            var page = service.SecurityPage!;
            Uri.TryCreate(page.Url, UriKind.Absolute, out var uri).ShouldBeTrue($"{service.Key}: {page.Url}");
            uri!.Scheme.ShouldBe(Uri.UriSchemeHttps, service.Key);
            uri.UserInfo.ShouldBeEmpty(service.Key);
            uri.Query.ShouldBeEmpty(service.Key);
            uri.Fragment.ShouldBeEmpty(service.Key);
            uri.IsDefaultPort.ShouldBeTrue(service.Key);
            page.Source.ShouldNotBeNullOrWhiteSpace();
            page.CheckedOn.ShouldBeGreaterThanOrEqualTo(oldest);
            foreach (var sender in page.Senders)
            {
                sender.ShouldBe(sender.ToLowerInvariant(), service.Key);
                ServiceDomainRule.Belongs(sender[(sender.LastIndexOf('@') + 1)..], service.ProvingDomains).ShouldBeTrue($"{sender} of {service.Key}");
            }
        }
    }

    [Test]
    public void Only_the_security_senders_seen_on_genuine_mail_are_listed()
    {
        KnownServices.All.Where(service => service.SecurityPage is { Senders.Count: > 0 })
            .ToDictionary(service => service.Key, service => service.SecurityPage!.Senders.Single())
            .ShouldBe(new Dictionary<string, string>
            {
                [KnownServices.FacebookKey] = "security@facebookmail.com",
                [KnownServices.MetaKey] = "noreply@account.meta.com",
            });
    }

    [Test]
    public void The_meta_account_claims_only_account_meta_com()
    {
        KnownServices.ByKey(KnownServices.MetaKey)!.ProvingDomains.ShouldBe(["account.meta.com"]);
        ServiceDomainRule.Claimed(["meta.com"]).ShouldBeNull();
        ServiceDomainRule.Claimed(["global.metamail.com"]).ShouldBeNull();
        ServiceDomainRule.Claimed(["account.meta.com.evil.example"]).ShouldBeNull();
        ServiceDomainRule.Claimed(["account.meta.com"])!.Key.ShouldBe(KnownServices.MetaKey);
    }

    [Test]
    public void The_entry_urls_differ_from_service_to_service()
    {
        KnownServices.All.Select(service => service.EntryUrl).ShouldBeUnique();
    }

    [Test]
    public void Keys_are_short_lower_case_ascii_and_unique()
    {
        KnownServices.All.Select(service => service.Key).ShouldBeUnique();
        KnownServices.All.ShouldAllBe(service =>
            service.Key.Length <= CogiArt.Auditus.Api.Domain.Constants.FieldLimits.ServiceKeyLength
            && service.Key.All(character => character >= 'a' && character <= 'z'));
    }
}
