// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// No API test can reach Telegram: the started test API resolves the Telegram connection factory to one that refuses to create a
/// connection.
/// </summary>
[TestFixture]
public class TelegramConnectionFactoryApiTests
{
    [Test]
    public void The_test_api_never_creates_a_real_telegram_connection()
    {
        using var factory = new AuditusApiFactory();

        factory.Services.GetRequiredService<ITelegramConnectionFactory>().ShouldBeOfType<UnreachableTelegramConnectionFactory>();
    }
}
