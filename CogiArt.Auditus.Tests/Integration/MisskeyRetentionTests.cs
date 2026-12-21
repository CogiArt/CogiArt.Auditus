// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using static CogiArt.Auditus.Tests.Integration.MisskeyPipelineRig;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The 90-day rule for a Misskey account: a notification at or before the retention floor is never taken (both sides of the boundary
/// are asserted), and the purge removes a Misskey reference whose message is older than the floor and keeps a newer one.
/// </summary>
[TestFixture]
public class MisskeyRetentionTests
{
    private static readonly DateTime Floor = Start.AddDays(-PipelineDefaults.NoteRetentionDays);

    private MisskeyPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MisskeyPipelineRig();
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task An_item_older_than_the_floor_is_not_taken()
    {
        await _rig.SeedAccountAsync(connectedUtc: Start.AddDays(-PipelineDefaults.NoteRetentionDays - 10));
        _rig.Add(1, created: Floor.AddSeconds(-1));
        _rig.Add(2, created: Floor);
        _rig.Add(3, created: Floor.AddSeconds(1));

        await _rig.RunAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([NoteExternalId(3)]);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task The_purge_removes_an_old_misskey_reference()
    {
        await _rig.SeedAccountAsync();
        await PurgeSeed.AddWaitingRefAsync(
            AccountId, NoteExternalId(1), ProcessingState.Pending, Start.AddDays(-1), ChatContext.Mention, MessagePlatform.Misskey, receivedUtc: Floor);
        await PurgeSeed.AddWaitingRefAsync(
            AccountId, NoteExternalId(2), ProcessingState.Pending, Start.AddDays(-1), ChatContext.Mention, MessagePlatform.Misskey,
            receivedUtc: Floor.AddSeconds(1));
        await using (var context = TestDatabase.CreateContext())
        {
            var due = await new MessagePurgeRepository(context).ListWaitingOlderThanAsync(Floor, 10, CancellationToken.None);
            due.Select(candidate => candidate.ExternalId).ShouldBe([NoteExternalId(1)]);
            due.Single().AccountKind.ShouldBe(SourceKind.Misskey);
        }

        await PurgeAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([NoteExternalId(2)]);
    }

    private async Task PurgeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await new NotePurgeService(
            new MessagePurgeRepository(context), _rig.Clock, Options.Create(new AuditusOptions { NotePurgeEnabled = true }),
            NullLogger<NotePurgeService>.Instance, batchPause: TimeSpan.Zero).PurgeAsync(CancellationToken.None);
    }
}
