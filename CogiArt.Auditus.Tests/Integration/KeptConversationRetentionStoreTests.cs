// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Retention;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The kept conversation retention against the guarded test database: nothing kept reads as null, a change is seen by another context
/// and after a restart, the library reads it in the running app, two changes never overlap, and a failure throws.
/// </summary>
[TestFixture]
public class KeptConversationRetentionStoreTests
{
    private const string ReadOnlyState = "25006";

    private static readonly byte[] First = [1, 2, 3];
    private static readonly byte[] Second = [4, 5];
    private static readonly TimeSpan Guard = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public Task TearDown() => TestDatabase.ResetAsync();

    [Test]
    public async Task Nothing_kept_reads_as_null_and_a_change_that_keeps_stores_nothing()
    {
        byte[]? seen = First;

        await ChangeAsync(kept =>
        {
            seen = kept;
            return null;
        });

        seen.ShouldBeNull();
        (await ReadAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_change_is_read_by_a_new_context_and_replaces_the_one_row()
    {
        await ChangeAsync(_ => First);
        (await ReadAsync()).ShouldBe(First);

        byte[]? seen = null;
        await ChangeAsync(kept =>
        {
            seen = kept;
            return Second;
        });

        seen.ShouldBe(First);
        (await ReadAsync()).ShouldBe(Second);
    }

    [Test]
    public async Task The_running_app_keeps_it_over_a_restart_and_the_library_reads_it()
    {
        var content = Encoding.UTF8.GetBytes("""{"days":365,"chosen":true}""");
        using (var factory = new AuditusApiFactory())
        {
            (await LoadedDaysAsync(factory)).ShouldBe(KcConversationRetention.DefaultDays);
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var store = scope.ServiceProvider.GetRequiredService<IKeptConversationRetention>();
                store.ShouldBeOfType<KeptConversationRetentionStore>();
                await store.ChangeAsync(_ => content, CancellationToken.None);
            }

            (await ReadInScopeAsync(factory)).ShouldBe(content);
        }

        using var restarted = new AuditusApiFactory();

        (await ReadInScopeAsync(restarted)).ShouldBe(content);
        (await LoadedDaysAsync(restarted)).ShouldBe(365);
    }

    [Test]
    public async Task A_second_change_waits_for_the_first_and_sees_what_it_stored()
    {
        using var inside = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var entered = new ManualResetEventSlim();
        byte[]? seen = null;
        var first = Task.Run(() => ChangeAsync(_ =>
        {
            inside.Set();
            release.Wait(Guard);
            return First;
        }));
        inside.Wait(Guard).ShouldBeTrue();

        var second = Task.Run(() => ChangeAsync(kept =>
        {
            seen = kept;
            entered.Set();
            return Second;
        }));
        var overlapped = entered.Wait(Quiet);
        release.Set();
        await Task.WhenAll(first, second).WaitAsync(Guard);

        overlapped.ShouldBeFalse();
        seen.ShouldBe(First);
        (await ReadAsync()).ShouldBe(Second);
    }

    [Test]
    public async Task A_read_that_cannot_be_completed_throws()
    {
        await using var context = TestDatabase.CreateUnreachableContext();

        await Should.ThrowAsync<Exception>(() => new KeptConversationRetentionStore(context).ReadAsync(CancellationToken.None));
    }

    [Test]
    public async Task A_write_that_cannot_be_completed_throws()
    {
        await using var context = TestDatabase.CreateReadOnlyContext();

        var failure = await Should.ThrowAsync<PostgresException>(
            () => new KeptConversationRetentionStore(context).ChangeAsync(_ => First, CancellationToken.None));

        failure.SqlState.ShouldBe(ReadOnlyState);
        (await ReadAsync()).ShouldBeNull();
    }

    // The library loads the value in the background after the start.
    private static async Task<int?> LoadedDaysAsync(AuditusApiFactory factory)
    {
        var retention = factory.Services.GetRequiredService<IConversationRetention>();
        using var limit = new CancellationTokenSource(Guard);
        while (retention.Days is null)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }

        return retention.Days;
    }

    private static async Task<byte[]?> ReadAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await new KeptConversationRetentionStore(context).ReadAsync(CancellationToken.None);
    }

    private static async Task ChangeAsync(Func<byte[]?, byte[]?> change)
    {
        await using var context = TestDatabase.CreateContext();
        await new KeptConversationRetentionStore(context).ChangeAsync(change, CancellationToken.None);
    }

    private static async Task<byte[]?> ReadInScopeAsync(AuditusApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IKeptConversationRetention>().ReadAsync(CancellationToken.None);
    }
}
