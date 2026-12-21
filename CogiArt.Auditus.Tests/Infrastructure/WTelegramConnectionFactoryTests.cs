// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Telegram;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

[TestFixture]
public class WTelegramConnectionFactoryTests
{
    [Test]
    public void Telegram_is_told_the_product_version()
    {
        WTelegramConnectionFactory.AppVersion.ShouldBe(ProductVersion.Current);
    }
}
