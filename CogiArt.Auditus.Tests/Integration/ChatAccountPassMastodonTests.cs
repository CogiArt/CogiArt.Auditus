// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Identity;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The shared chat pass writes the error of the account's own kind when the time budget of its re-read is used up: a Mastodon account
/// never shows the Slack error.
/// </summary>
[TestFixture]
public class ChatAccountPassMastodonTests
{
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string Host = "social.example";
    private const string ExternalId = "10011:50011";
    private const string LaterExternalId = "10012:50012";

    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private ManualTimeProvider _time = null!;
    private FakeChatSourceReader _chatReader = null!;
    private FakeDistiller _distiller = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(new DateTimeOffset(Now));
        _chatReader = new FakeChatSourceReader();
        _distiller = new FakeDistiller();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
    }

    [Test]
    public async Task A_time_limit_in_the_re_read_of_a_mastodon_account_writes_the_mastodon_time_limit_error_not_the_slack_one()
    {
        await SeedAsync();
        _chatReader.DuringFetch = _ =>
        {
            _time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
            return Task.CompletedTask;
        };

        await using var context = TestDatabase.CreateContext();
        await CreatePipeline(context).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastError.ShouldBe(SourceAccountErrors.MastodonTimeLimit);
        _chatReader.StoredFetches.ShouldBeEmpty();
        _distiller.DistilledExternalIds.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_time_limit_the_waiting_mastodon_message_is_read_again_and_no_error_is_written()
    {
        await SeedAsync();
        _chatReader.StoredMessages[ExternalId] = new SourceMessage(
            0, ExternalId, "Bob", "bob@remote.example", Host, Now.AddHours(-1), "Hello", false, MessagePlatform.Mastodon, ChatContext.Mention);

        await using var context = TestDatabase.CreateContext();
        await CreatePipeline(context).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastError.ShouldBeNull();
        _chatReader.StoredFetches.ShouldBe([ExternalId]);
        _distiller.DistilledExternalIds.ShouldBe([ExternalId]);
    }

    [Test]
    public async Task A_refused_request_uses_attempts_of_its_message_only_and_the_message_is_listed_as_given_up()
    {
        await SeedAsync();
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.MessageRefs.Add(new MessageRef
            {
                Id = Guid.NewGuid(), SourceAccountId = AccountId, ExternalId = LaterExternalId, Platform = MessagePlatform.Mastodon,
                SenderName = "Bob", SenderAddress = "bob@remote.example", Subject = Host, ReceivedUtc = Now.AddMinutes(-90),
                State = ProcessingState.Pending, CreatedUtc = Now, ChatContext = ChatContext.Mention,
            });
            await seed.SaveChangesAsync();
        }

        foreach (var externalId in new[] { ExternalId, LaterExternalId })
        {
            _chatReader.StoredMessages[externalId] = new SourceMessage(
                0, externalId, "Bob", "bob@remote.example", Host, Now.AddHours(-1), "Hello", false, MessagePlatform.Mastodon, ChatContext.Mention);
        }

        _distiller.NoteFactory = message => message.ExternalId == ExternalId
            ? throw new PseudonymRefusedException()
            : new DistilledNote("Topic", "Gist", null, null, 3, "Reason", "en", NoteKind.Notification);

        for (var pass = 1; pass <= PipelineDefaults.MaxMessageAttempts; pass++)
        {
            await using var context = TestDatabase.CreateContext();
            await CreatePipeline(context).RunOnceAsync(CancellationToken.None);

            await using var check = TestDatabase.CreateContext();
            (await check.MessageRefs.SingleAsync(message => message.ExternalId == LaterExternalId)).State.ShouldBe(ProcessingState.Distilled);
            var refused = await check.MessageRefs.SingleAsync(message => message.ExternalId == ExternalId);
            refused.Attempts.ShouldBe(pass);
            refused.State.ShouldBe(pass < PipelineDefaults.MaxMessageAttempts ? ProcessingState.Pending : ProcessingState.Failed);
        }

        await using var listed = TestDatabase.CreateContext();
        var failed = await new MessageRepository(listed).ListFailedAsync(new FailedListFilter(), CancellationToken.None);
        failed.Items.ShouldHaveSingleItem().ExternalId.ShouldBe(ExternalId);
    }

    private async Task SeedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = AccountId, Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "Mastodon", Host = Host,
            Port = 443, UseSsl = true, UserName = "owner@social.example", ProtectedSecret = _protector.Protect(Token), IsEnabled = true,
            CreatedUtc = Now.AddDays(-30), ExternalUserId = "109", ProcessingMode = SourceProcessingMode.Distill,
            ChatBacklogBoundaryUtc = Now.AddDays(-30), ChatBacklogClosedUtc = Now.AddDays(-29),
        });
        context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = AccountId, ExternalId = ExternalId, Platform = MessagePlatform.Mastodon,
            SenderName = "Bob", SenderAddress = "bob@remote.example", Subject = Host, ReceivedUtc = Now.AddMinutes(-100),
            State = ProcessingState.Pending, CreatedUtc = Now, ChatContext = ChatContext.Mention,
        });
        await context.SaveChangesAsync();
    }

    private DistillPipeline CreatePipeline(AuditusDbContext context) => new(
        new SourceAccountRepository(context), new MessageRepository(context), new LlmUsageRepository(context), new FakeSourceReader(),
        _chatReader, new ChatCursorRepository(context), _distiller, new FakeBulkChecker(),
        new MailboxCredentialResolver(
            new SourceAccountRepository(context), _protector, Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System), Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now), new FakeLlmProviderFactory(),
        new FixedAuditusSettingsProvider(new EffectiveAuditusSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
        NullLogger<DistillPipeline>.Instance, _time);
}
