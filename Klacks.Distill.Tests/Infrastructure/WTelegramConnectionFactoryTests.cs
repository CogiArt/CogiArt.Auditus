// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class WTelegramConnectionFactoryTests
{
    [Test]
    public void Telegram_is_told_the_product_version()
    {
        WTelegramConnectionFactory.AppVersion.ShouldBe(ProductVersion.Current);
    }
}
