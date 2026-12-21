// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The pass never reads a linked-device account and never writes to it: no reader, no resolver, no error, no sync time, no cursor.
/// </summary>
[TestFixture]
public class LinkedDevicePipelineSkipTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public async Task A_pass_skips_a_linked_device_account_without_a_write(SourceKind kind)
    {
        var accountId = Guid.NewGuid();
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.SourceAccounts.Add(new SourceAccount
            {
                Id = accountId, Kind = kind, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = "WA", UserName = "Owner (…42)",
                ProtectedSecret = "protected", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly,
                ExternalUserId = LinkedDeviceTestData.SelfKey, CreatedUtc = Now.AddDays(-1),
            });
            await seed.SaveChangesAsync();
        }

        var reader = Substitute.For<ISourceReader>();
        var chatReader = Substitute.For<IChatSourceReader>();
        var credentials = Substitute.For<IMailboxCredentialResolver>();
        await using var context = TestDatabase.CreateContext();
        var pipeline = new DistillPipeline(
            new SourceAccountRepository(context), new MessageRepository(context), new LlmUsageRepository(context), reader, chatReader,
            new ChatCursorRepository(context), new FakeDistiller(), new FakeBulkChecker(), credentials, new FixedClock(Now),
            new FakeLlmProviderFactory(), new FixedAuditusSettingsProvider(new EffectiveAuditusSettings("de", 0, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance);

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        result.Fetched.ShouldBe(0);
        result.Notified.ShouldBe(0);
        await credentials.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
        await chatReader.DidNotReceiveWithAnyArgs().FetchNewAsync(default!, default!, default, default!, default!, default!, default);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync();
        (stored.LastError, stored.LastSyncUtc, stored.ChatBacklogBoundaryUtc, stored.ChatBacklogTaken, stored.ChatBacklogClosedUtc)
            .ShouldBe((null, null, null, 0, null));
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
    }
}
