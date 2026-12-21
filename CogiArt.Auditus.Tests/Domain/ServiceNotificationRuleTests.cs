// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

/// <summary>
/// Only a stored, verified reference from one of the service's notification senders skips the bulk check (design D14.3).
/// </summary>
[TestFixture]
public class ServiceNotificationRuleTests
{
    [TestCase(ServiceAuthenticity.Verified, "notifications@github.com", true)]
    [TestCase(ServiceAuthenticity.Verified, "Notifications@GitHub.com", true)]
    [TestCase(ServiceAuthenticity.Verified, "noreply@github.com", false)]
    [TestCase(ServiceAuthenticity.Failed, "notifications@github.com", false)]
    [TestCase(ServiceAuthenticity.None, "notifications@github.com", false)]
    public void Only_a_verified_notification_sender_skips_the_bulk_check(ServiceAuthenticity authenticity, string sender, bool skips)
    {
        var reference = new MessageRef
        {
            ServiceAuthenticity = authenticity,
            ServiceKey = authenticity == ServiceAuthenticity.None ? null : KnownServices.GitHubKey,
            SenderAddress = sender,
        };

        ServiceNotificationRule.SkipsBulkCheck(reference).ShouldBe(skips);
    }

    [TestCase(KnownServices.FacebookKey, "notification@facebookmail.com")]
    [TestCase(KnownServices.InstagramKey, "no-reply@mail.instagram.com")]
    [TestCase(KnownServices.LinkedInKey, "messages-noreply@linkedin.com")]
    [TestCase(KnownServices.RedditKey, "noreply@redditmail.com")]
    public void A_verified_mail_of_a_social_service_takes_the_bulk_check_until_its_senders_are_confirmed(string key, string sender)
    {
        var reference = new MessageRef { ServiceAuthenticity = ServiceAuthenticity.Verified, ServiceKey = key, SenderAddress = sender };

        ServiceNotificationRule.SkipsBulkCheck(reference).ShouldBeFalse();
    }
}
