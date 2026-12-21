// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Handlers;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

[TestFixture]
public class ListBulkMessagesQueryHandlerTests
{
    [Test]
    public async Task The_bulk_page_is_read_with_the_filter_and_returned_unchanged()
    {
        var repository = Substitute.For<IMessageRepository>();
        var item = new BulkMessageItem(
            Guid.NewGuid(), Guid.NewGuid(), "Private", MessagePlatform.Mail, "Shop", "news@shop.example", "Weekly digest",
            new DateTime(2026, 11, 26, 7, 0, 0, DateTimeKind.Utc), true, false);
        var filter = new BulkListFilter { WaitingOnly = true, Page = 2, PageSize = 10 };
        var page = new PagedList<BulkMessageItem>([item], 11, 2, 10);
        repository.ListBulkAsync(filter, Arg.Any<CancellationToken>()).Returns(page);
        var handler = new ListBulkMessagesQueryHandler(repository);

        var result = await handler.Handle(new ListBulkMessagesQuery(filter), CancellationToken.None);

        result.ShouldBeSameAs(page);
        await repository.Received(1).ListBulkAsync(filter, Arg.Any<CancellationToken>());
    }
}
