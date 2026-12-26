// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Infrastructure;
using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The assistant history against the guarded test database (<c>auditus_test</c>): the thread expiring as a whole after its last message on an injected clock, the
/// read side that returns nothing of an expired thread even before the sweep, the delete of everything, and the length limit the database holds.
/// </summary>
[TestFixture]
public class AssistantHistoryRepositoryTests
{
    private const string CheckViolation = "23514";
    private const string ContentMarker = "history-content-marker-3e7a";
    private const int ReadTake = 10;
    private const int Seeded = 12;

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    private static readonly TimeSpan Retention = TimeSpan.FromDays(KcConversationRetention.Days);

    [Test]
    public async Task A_thread_whose_last_message_is_five_days_old_is_hidden_and_deleted_as_a_whole()
    {
        await AddRawAsync(Message(AssistantRole.User, "older", Now.UtcDateTime - Retention - TimeSpan.FromDays(1)));
        await AddRawAsync(Message(AssistantRole.Assistant, "exactly five days", Now.UtcDateTime - Retention));

        await using var context = TestDatabase.CreateContext();
        (await NewRepository(context).ListAsync(ReadTake, CancellationToken.None)).ShouldBeEmpty();
        (await NewRepository(context).DeleteExpiredAsync(CancellationToken.None)).ShouldBe(2);
        (await context.AssistantMessages.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_thread_with_a_younger_message_stays_with_its_old_ones()
    {
        await AddRawAsync(Message(AssistantRole.User, "old", Now.UtcDateTime - Retention - TimeSpan.FromDays(30)));
        await AddRawAsync(Message(AssistantRole.Assistant, "young", Now.UtcDateTime - Retention + TimeSpan.FromMinutes(1)));

        await using var context = TestDatabase.CreateContext();
        (await NewRepository(context).DeleteExpiredAsync(CancellationToken.None)).ShouldBe(0);
        (await NewRepository(context).ListAsync(ReadTake, CancellationToken.None)).Select(message => message.Content).ShouldBe(["old", "young"]);
    }

    [Test]
    public async Task A_new_message_does_not_bring_an_expired_thread_back()
    {
        await AddRawAsync(Message(AssistantRole.User, "expired", Now.UtcDateTime - Retention));

        await using var context = TestDatabase.CreateContext();
        await NewRepository(context).AddAsync([Message(AssistantRole.User, "new", Now.UtcDateTime)], CancellationToken.None);

        (await context.AssistantMessages.AsNoTracking().Select(message => message.Content).ToListAsync()).ShouldBe(["new"]);
    }

    [Test]
    public async Task A_read_returns_the_newest_rows_oldest_first_and_cuts_to_the_take()
    {
        for (var index = 0; index < Seeded; index++)
        {
            await AddRawAsync(Message(index % 2 == 0 ? AssistantRole.User : AssistantRole.Assistant, $"row {index}", Now.UtcDateTime.AddMinutes(-Seeded + index)));
        }

        await using var context = TestDatabase.CreateContext();
        var listed = await NewRepository(context).ListAsync(ReadTake, CancellationToken.None);

        listed.Select(message => message.Content).ShouldBe(Enumerable.Range(Seeded - ReadTake, ReadTake).Select(index => $"row {index}"));
        listed.Select(message => message.Role).ShouldBe(Enumerable.Range(Seeded - ReadTake, ReadTake)
            .Select(index => index % 2 == 0 ? AssistantRole.User : AssistantRole.Assistant));
    }

    [Test]
    public async Task Several_messages_are_stored_together_and_keep_their_role_and_time()
    {
        var first = Message(AssistantRole.User, "question", Now.UtcDateTime.AddMinutes(-1));
        var second = Message(AssistantRole.Assistant, "answer", Now.UtcDateTime);
        await using (var context = TestDatabase.CreateContext())
        {
            await NewRepository(context).AddAsync([first, second], CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var stored = await check.AssistantMessages.AsNoTracking().OrderBy(message => message.CreatedUtc).ToListAsync();
        stored.Select(message => (message.Id, message.Role, message.Content, message.CreatedUtc)).ShouldBe(
            [(first.Id, AssistantRole.User, "question", first.CreatedUtc), (second.Id, AssistantRole.Assistant, "answer", second.CreatedUtc)]);
    }

    [Test]
    public async Task Clear_deletes_every_row()
    {
        await AddRawAsync(Message(AssistantRole.User, "one", Now.UtcDateTime));
        await AddRawAsync(Message(AssistantRole.Assistant, "two", Now.UtcDateTime));
        await AddRawAsync(Message(AssistantRole.User, "ancient", Now.UtcDateTime.AddDays(-400)));

        int deleted;
        await using (var context = TestDatabase.CreateContext())
        {
            deleted = await NewRepository(context).DeleteAllAsync(CancellationToken.None);
        }

        deleted.ShouldBe(3);
        await using var check = TestDatabase.CreateContext();
        (await check.AssistantMessages.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Content_longer_than_the_limit_is_refused_by_the_database()
    {
        await using var context = TestDatabase.CreateContext();
        context.AssistantMessages.Add(Message(AssistantRole.User, new string('x', AssistantDefaults.MaxStoredChars + 1), Now.UtcDateTime));

        var failure = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());

        failure.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(CheckViolation);
        failure.InnerException.ShouldBeOfType<PostgresException>().ConstraintName.ShouldBe(AssistantMessageCheckConstraints.ContentLengthName);
    }

    [Test]
    public async Task Content_of_exactly_the_limit_is_stored()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.AssistantMessages.Add(Message(AssistantRole.User, new string('x', AssistantDefaults.MaxStoredChars), Now.UtcDateTime));
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.AssistantMessages.CountAsync()).ShouldBe(1);
    }

    [Test]
    public void The_string_form_of_a_stored_message_has_no_content()
    {
        var message = Message(AssistantRole.User, ContentMarker, Now.UtcDateTime);

        message.ToString().ShouldNotContain(ContentMarker);
    }

    private static AssistantHistoryRepository NewRepository(AuditusDbContext context) =>
        new(context, new ManualTimeProvider(Now));

    private static AssistantMessage Message(AssistantRole role, string content, DateTime createdUtc) =>
        new() { Id = Guid.NewGuid(), Role = role, Content = content, CreatedUtc = createdUtc };

    private static async Task AddRawAsync(AssistantMessage message)
    {
        await using var context = TestDatabase.CreateContext();
        context.AssistantMessages.Add(message);
        await context.SaveChangesAsync();
    }
}
