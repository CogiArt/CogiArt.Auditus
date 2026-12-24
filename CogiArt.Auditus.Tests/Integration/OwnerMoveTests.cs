// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Common.Api.AppLink.Source;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The steps that move the sign-in to another app and back, on the real database: what each one changes, what it refuses without a
/// change, and that a second run of a step that is done changes nothing.
/// </summary>
[TestFixture]
public class OwnerMoveTests
{
    private const string Hash = "owner-move-hash";
    private const string OtherHash = "owner-move-other-hash";
    private const string Secret = "protected-secret";
    private const long Step = 10;
    private const string UnknownMark = "a value of a later version";

    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = Now.AddMinutes(5);
    private static readonly TimeSpan Blocked = TimeSpan.FromMilliseconds(500);
    private static readonly OwnerMoveConditions Ready = new(AuthenticatorRequired: true, ConnectionStands: true, MarkerPresent: false);

    private Guid _passwordSession;
    private Guid _passkeySession;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await SeedOwnerAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task The_state_names_the_phase_and_the_number()
    {
        var number = Guid.NewGuid();

        (await StateAsync()).ShouldBe(new OwnerMoveState(OwnerMovePhase.None, null));
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        (await StateAsync()).ShouldBe(new OwnerMoveState(OwnerMovePhase.Running, number));
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, number);
        (await StateAsync()).ShouldBe(new OwnerMoveState(OwnerMovePhase.Moved, number));
        await OwnerMoveMark.SetAsync(UnknownMark, null);
        (await StateAsync()).ShouldBe(new OwnerMoveState(OwnerMovePhase.Unknown, null));
        await TestDatabase.RemoveOwnerAsync();
        (await StateAsync()).ShouldBe(new OwnerMoveState(OwnerMovePhase.None, null));
    }

    [Test]
    public async Task The_beginning_closes_the_door_and_ends_the_sessions_no_passkey_signed_in()
    {
        await SeedWaitingLinkCodeAsync();
        var before = await ReadOwnerAsync();

        var beginning = await BeginAsync(Ready);

        beginning.Refusal.ShouldBeNull();
        var after = await ReadOwnerAsync();
        after.OwnDoorMark.ShouldBe(OwnDoorMarks.MoveRunning);
        after.MoveNumber.ShouldBe(beginning.Number);
        after.CredentialVersion.ShouldBe(before.CredentialVersion + 1);
        after.PasswordHash.ShouldBe(Hash);
        after.HasTotp.ShouldBeTrue();
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync()).ShouldBe(0);
        (await context.OwnerRecoveryCodes.CountAsync()).ShouldBe(1);
        (await RevokedAsync(_passwordSession)).ShouldBe(Later);
        (await RevokedAsync(_passkeySession)).ShouldBeNull();
    }

    [Test]
    public async Task A_second_beginning_names_the_same_number_and_changes_nothing()
    {
        var first = await BeginAsync(Ready);
        var version = await ActingSession.VersionAsync();

        var second = await BeginAsync(new OwnerMoveConditions(AuthenticatorRequired: true, ConnectionStands: false, MarkerPresent: true));

        second.ShouldBe(first);
        (await ActingSession.VersionAsync()).ShouldBe(version);
    }

    [Test]
    public async Task Without_an_owner_no_move_begins()
    {
        await TestDatabase.RemoveOwnerAsync();

        (await BeginAsync(Ready)).ShouldBe(new OwnerMoveBeginning(null, OwnerMoveRefusal.NoOwner));
    }

    [TestCase(OwnDoorMarks.AtHouse)]
    [TestCase(UnknownMark)]
    public async Task With_another_mark_no_move_begins(string mark)
    {
        await OwnerMoveMark.SetAsync(mark, Guid.NewGuid());

        await ShouldRefuseAsync(Ready, OwnerMoveRefusal.DoorClosed);
    }

    [Test]
    public Task With_the_marker_file_no_move_begins() =>
        ShouldRefuseAsync(Ready with { MarkerPresent = true }, OwnerMoveRefusal.MarkerPresent);

    [Test]
    public Task Without_a_standing_connection_no_move_begins() =>
        ShouldRefuseAsync(Ready with { ConnectionStands = false }, OwnerMoveRefusal.NotConnected);

    [TestCase(true)]
    [TestCase(false)]
    public async Task Without_the_authenticator_app_a_move_begins_only_where_none_is_required(bool required)
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters
                .SetProperty(owner => owner.ProtectedTotpSecret, (string?)null)
                .SetProperty(owner => owner.TotpLastStep, (long?)null)
                .SetProperty(owner => owner.TotpEnrolledUtc, (DateTime?)null));
        }

        (await BeginAsync(Ready with { AuthenticatorRequired = required })).Refusal
            .ShouldBe(required ? OwnerMoveRefusal.AuthenticatorMissing : null);
    }

    [Test]
    public async Task An_announced_change_stops_the_beginning()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.PendingSecurityChanges.Add(new PendingSecurityChange
            {
                Id = Guid.NewGuid(),
                OwnerId = SingleRowIds.OwnerAccount,
                Kind = SignInEventKind.PasswordChange,
                RequestedUtc = Now,
                EffectiveUtc = Later.AddHours(1),
            });
            await context.SaveChangesAsync();
        }

        await ShouldRefuseAsync(Ready, OwnerMoveRefusal.ChangeAnnounced);
    }

    [Test]
    public async Task A_passkey_in_its_wait_stops_the_beginning()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerPasskeys.ExecuteUpdateAsync(
                setters => setters.SetProperty(passkey => passkey.UntrustedUntilUtc, Later.AddHours(1)));
        }

        await ShouldRefuseAsync(Ready, OwnerMoveRefusal.PasskeyWaiting);
    }

    [Test]
    public async Task An_active_session_of_the_recovery_way_stops_the_beginning()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.OwnerSessions.Where(session => session.Id == _passwordSession)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RecoveryRestricted, true));
        }

        await ShouldRefuseAsync(Ready, OwnerMoveRefusal.RecoverySessionActive);
    }

    [TestCase(OwnerAuthMethod.PasswordTotp)]
    [TestCase(OwnerAuthMethod.Passkey)]
    public async Task A_sign_in_checked_before_the_beginning_opens_no_session(OwnerAuthMethod method)
    {
        var read = await ActingSession.VersionAsync();
        await BeginAsync(Ready);
        await using var context = TestDatabase.CreateContext();

        (await new OwnerSessionRepository(context).AddAsync(
            NewSession(method, Later), read, OwnerSessionDefaults.MaxActive, null, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task A_beginning_waits_for_a_password_change_and_the_late_change_after_it_writes_nothing()
    {
        await using var changing = TestDatabase.CreateContext();
        await using var transaction = await changing.Database.BeginTransactionAsync();
        await changing.Database.ExecuteSqlAsync($"UPDATE owner_account SET password_hash = {OtherHash}");

        var beginning = BeginAsync(Ready);
        (await Task.WhenAny(beginning, Task.Delay(Blocked))).ShouldNotBe(beginning);
        await transaction.CommitAsync();

        (await beginning).Number.ShouldNotBeNull();
        await using var context = TestDatabase.CreateContext();
        (await new OwnerAccountRepository(context).SavePasswordAsync(
            Hash, Later, _passkeySession, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBeFalse();
        (await ReadOwnerAsync()).PasswordHash.ShouldBe(OtherHash);
    }

    [Test]
    public async Task Handing_over_empties_the_own_credentials_and_ends_every_session()
    {
        var number = await BeginNumberAsync();
        await SeedWaitingLinkCodeAsync();
        var version = await ActingSession.VersionAsync();

        (await CommitAsync(number, MoveMarker.Of(number))).ShouldBeTrue();

        await ShouldHaveMovedAsync(number, version + 1);
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync()).ShouldBe(0);
        (await context.OwnerPasskeys.CountAsync()).ShouldBe(1);
        (await StateAsync()).ShouldBe(new OwnerMoveState(OwnerMovePhase.Moved, number));
    }

    [Test]
    public async Task Handing_over_twice_is_done_and_asks_for_no_file()
    {
        var number = await BeginNumberAsync();
        await CommitAsync(number, MoveMarker.Of(number));
        var version = await ActingSession.VersionAsync();

        (await CommitAsync(number, MoveMarker.Absent)).ShouldBeTrue();
        (await CommitAsync(Guid.NewGuid(), MoveMarker.Of(number))).ShouldBeFalse();

        (await ActingSession.VersionAsync()).ShouldBe(version);
    }

    [Test]
    public async Task Nothing_is_handed_over_without_the_file_that_names_the_running_move()
    {
        var number = await BeginNumberAsync();
        var other = Guid.NewGuid();
        var version = await ActingSession.VersionAsync();

        (await CommitAsync(number, MoveMarker.Absent)).ShouldBeFalse();
        (await CommitAsync(number, MoveMarker.Invalid)).ShouldBeFalse();
        (await CommitAsync(number, MoveMarker.Of(other))).ShouldBeFalse();
        (await CommitAsync(other, MoveMarker.Of(other))).ShouldBeFalse();

        var owner = await ReadOwnerAsync();
        (owner.PasswordHash, owner.OwnDoorMark, owner.CredentialVersion).ShouldBe((Hash, OwnDoorMarks.MoveRunning, version));
    }

    [Test]
    public async Task Nothing_is_handed_over_from_an_open_door_or_with_a_used_number()
    {
        var number = Guid.NewGuid();
        (await CommitAsync(number, MoveMarker.Of(number))).ShouldBeFalse();

        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        await UseUpAsync(number, OwnerMoveEnd.Aborted);
        (await CommitAsync(number, MoveMarker.Of(number))).ShouldBeFalse();

        (await ReadOwnerAsync()).PasswordHash.ShouldBe(Hash);
    }

    [Test]
    public async Task A_failure_in_the_middle_of_handing_over_changes_nothing()
    {
        var number = await BeginNumberAsync();
        var version = await ActingSession.VersionAsync();
        await using var blocker = TestDatabase.CreateContext();
        await using var transaction = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE owner_recovery_code IN ACCESS EXCLUSIVE MODE");
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.OpenConnectionAsync();
            await context.Database.ExecuteSqlRawAsync("SET lock_timeout = '200ms'");

            await Should.ThrowAsync<Exception>(
                () => new OwnerMove(context).CommitAsync(number, MoveMarker.Of(number), Later, CancellationToken.None));
        }

        await transaction.RollbackAsync();
        var owner = await ReadOwnerAsync();
        (owner.PasswordHash, owner.OwnDoorMark, owner.CredentialVersion).ShouldBe((Hash, OwnDoorMarks.MoveRunning, version));
        owner.HasTotp.ShouldBeTrue();
        (await RevokedAsync(_passkeySession)).ShouldBeNull();
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.MoveRunning)]
    public async Task The_catch_up_hands_over_from_an_open_door_and_from_the_same_running_move(string? mark)
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(mark, mark is null ? null : number);
        var version = await ActingSession.VersionAsync();

        (await CatchUpAsync(number)).ShouldBeTrue();
        await ShouldHaveMovedAsync(number, version + 1);

        (await CatchUpAsync(number)).ShouldBeTrue();
        (await ActingSession.VersionAsync()).ShouldBe(version + 1);
    }

    [Test]
    public async Task The_catch_up_refuses_another_running_move_an_unknown_mark_a_used_number_and_a_missing_owner()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, Guid.NewGuid());
        (await CatchUpAsync(number)).ShouldBeFalse();
        await OwnerMoveMark.SetAsync(UnknownMark, null);
        (await CatchUpAsync(number)).ShouldBeFalse();
        await OwnerMoveMark.SetAsync(null, null);
        await UseUpAsync(number, OwnerMoveEnd.MovedBack);
        (await CatchUpAsync(number)).ShouldBeFalse();
        (await ReadOwnerAsync()).PasswordHash.ShouldBe(Hash);
        await TestDatabase.RemoveOwnerAsync();
        (await CatchUpAsync(Guid.NewGuid())).ShouldBeFalse();
    }

    [Test]
    public async Task An_abort_opens_the_door_with_the_old_credentials_and_uses_the_number_up()
    {
        var number = await BeginNumberAsync();
        await SeedWaitingLinkCodeAsync();
        var version = await ActingSession.VersionAsync();

        (await AbortAsync(number)).ShouldBeTrue();

        var owner = await ReadOwnerAsync();
        (owner.OwnDoorMark, owner.MoveNumber, owner.PasswordHash, owner.CredentialVersion).ShouldBe(((string?)null, (Guid?)null, Hash, version + 1));
        owner.HasTotp.ShouldBeTrue();
        (await UsedAsync()).ShouldBe([(number, OwnerMoveEnd.Aborted)]);
        await using var context = TestDatabase.CreateContext();
        (await context.Set<AppLinkClient>().CountAsync()).ShouldBe(0);
        (await context.OwnerRecoveryCodes.CountAsync()).ShouldBe(1);
        (await StateAsync()).Phase.ShouldBe(OwnerMovePhase.None);
        (await AbortAsync(number)).ShouldBeTrue();
        (await CatchUpAsync(number)).ShouldBeFalse();
        (await BeginNumberAsync()).ShouldNotBe(number);
    }

    [Test]
    public async Task With_the_marker_file_nothing_is_aborted_also_with_an_open_door()
    {
        await using (var open = TestDatabase.CreateContext())
        {
            (await new OwnerMove(open).AbortAsync(Guid.NewGuid(), markerPresent: true, Later, CancellationToken.None)).ShouldBeFalse();
        }

        var number = await BeginNumberAsync();
        await using var context = TestDatabase.CreateContext();
        (await new OwnerMove(context).AbortAsync(number, markerPresent: true, Later, CancellationToken.None)).ShouldBeFalse();
        (await StateAsync()).Phase.ShouldBe(OwnerMovePhase.Running);
    }

    [Test]
    public async Task Another_number_a_moved_sign_in_and_an_unknown_mark_are_not_aborted()
    {
        var number = await BeginNumberAsync();
        (await AbortAsync(Guid.NewGuid())).ShouldBeFalse();
        await CommitAsync(number, MoveMarker.Of(number));
        (await AbortAsync(number)).ShouldBeFalse();
        await OwnerMoveMark.SetAsync(UnknownMark, number);
        (await AbortAsync(number)).ShouldBeFalse();

        (await UsedAsync()).ShouldBeEmpty();
    }

    [TestCase(OwnDoorMarks.MoveRunning)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task Taking_back_removes_the_owner_lifts_the_locks_and_uses_both_numbers_up(string mark)
    {
        var stored = Guid.NewGuid();
        var named = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(mark, stored);
        await SeedWaitingLinkCodeAsync();
        await SeedConnectedAppAsync();
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.AuthThrottles.Add(new AuthThrottleEntry { Key = "pw:global", Failures = 3, WindowStartUtc = Now });
            await seed.SaveChangesAsync();
        }

        (await TakeBackAsync(MoveMarker.Of(named))).ShouldBe(OwnerMoveBack.Done);

        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(0);
        (await context.OwnerSessions.CountAsync()).ShouldBe(0);
        (await context.OwnerPasskeys.CountAsync()).ShouldBe(0);
        (await context.AuthThrottles.CountAsync()).ShouldBe(0);
        (await context.Set<AppLinkClient>().SingleAsync()).State.ShouldBe(AppLinkClientState.Active);
        (await UsedAsync()).ShouldBe([(stored, OwnerMoveEnd.MovedBack), (named, OwnerMoveEnd.MovedBack)], ignoreOrder: true);
        var logged = await context.SignInEvents.SingleAsync();
        (logged.Kind, logged.Outcome, logged.OccurredUtc).ShouldBe((SignInEventKind.SignInReset, SignInEventOutcome.Succeeded, Later));
    }

    [Test]
    public async Task Taking_back_works_without_the_marker_file_and_with_an_unknown_mark()
    {
        await OwnerMoveMark.SetAsync(UnknownMark, null);

        (await TakeBackAsync(MoveMarker.Absent)).ShouldBe(OwnerMoveBack.Done);

        (await StateAsync()).Phase.ShouldBe(OwnerMovePhase.None);
        (await UsedAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_run_finds_the_used_number_and_keeps_a_password_set_meanwhile()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, number);
        (await TakeBackAsync(MoveMarker.Of(number))).ShouldBe(OwnerMoveBack.Done);

        (await TakeBackAsync(MoveMarker.Of(number))).ShouldBe(OwnerMoveBack.DoneBefore);
        await SeedOwnerAsync();
        (await TakeBackAsync(MoveMarker.Of(number))).ShouldBe(OwnerMoveBack.DoneBefore);

        (await ReadOwnerAsync()).PasswordHash.ShouldBe(Hash);
        (await CatchUpAsync(number)).ShouldBeFalse();
    }

    [Test]
    public async Task With_a_mark_a_file_that_names_an_old_used_number_is_no_short_way()
    {
        var old = Guid.NewGuid();
        await UseUpAsync(old, OwnerMoveEnd.Aborted);
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, Guid.NewGuid());

        (await TakeBackAsync(MoveMarker.Of(old))).ShouldBe(OwnerMoveBack.Done);

        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(0);
        (await UsedAsync()).ShouldContain((old, OwnerMoveEnd.Aborted));
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.MoveRunning)]
    [TestCase(OwnDoorMarks.AtHouse)]
    [TestCase(UnknownMark)]
    public async Task A_marker_file_without_a_number_is_refused_until_a_fresh_number_stands_there(string? mark)
    {
        var stored = mark is null ? (Guid?)null : Guid.NewGuid();
        await OwnerMoveMark.SetAsync(mark, stored);
        var before = await ReadOwnerAsync();
        var asked = false;
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerMove(context).TakeBackAsync(
                MoveMarker.Invalid, () => asked = true, Later, CancellationToken.None)).ShouldBe(OwnerMoveBack.MarkerUnreadable);
        }

        asked.ShouldBeFalse();
        var after = await ReadOwnerAsync();
        (after.OwnDoorMark, after.MoveNumber, after.CredentialVersion).ShouldBe((before.OwnDoorMark, before.MoveNumber, before.CredentialVersion));
        (await UsedAsync()).ShouldBeEmpty();

        var fresh = Guid.NewGuid();
        (await TakeBackAsync(MoveMarker.Of(fresh))).ShouldBe(OwnerMoveBack.Done);
        (await UsedAsync()).Select(used => used.Number).ShouldBe(new[] { stored, fresh }.OfType<Guid>(), ignoreOrder: true);
    }

    [Test]
    public async Task A_marker_file_without_a_number_is_refused_without_an_owner_too()
    {
        await TestDatabase.RemoveOwnerAsync();

        (await TakeBackAsync(MoveMarker.Invalid)).ShouldBe(OwnerMoveBack.MarkerUnreadable);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task With_an_open_door_or_no_owner_an_unused_number_takes_the_whole_way(bool ownerExists)
    {
        if (!ownerExists)
        {
            await TestDatabase.RemoveOwnerAsync();
        }

        var number = Guid.NewGuid();

        (await TakeBackAsync(MoveMarker.Of(number))).ShouldBe(OwnerMoveBack.Done);

        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(0);
        (await context.OwnerMovesUsed.AnyAsync(used => used.Number == number)).ShouldBeTrue();
    }

    [Test]
    public async Task Without_a_mark_and_a_file_there_is_nothing_to_take_back()
    {
        (await TakeBackAsync(MoveMarker.Absent)).ShouldBe(OwnerMoveBack.NothingToTakeBack);

        (await ReadOwnerAsync()).PasswordHash.ShouldBe(Hash);
    }

    [Test]
    public async Task While_the_old_setup_code_cannot_be_deleted_nothing_is_taken_back()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, number);

        (await TakeBackAsync(MoveMarker.Of(number), setupCodeDeleted: false)).ShouldBe(OwnerMoveBack.SetupCodeKept);

        (await StateAsync()).ShouldBe(new OwnerMoveState(OwnerMovePhase.Moved, number));
        (await UsedAsync()).ShouldBeEmpty();
    }

    private static async Task<OwnerMoveState> StateAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerMove(context).ReadStateAsync(CancellationToken.None);
    }

    private static async Task<OwnerMoveBeginning> BeginAsync(OwnerMoveConditions conditions)
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerMove(context).BeginAsync(conditions, Later, CancellationToken.None);
    }

    private static async Task<Guid> BeginNumberAsync() => (await BeginAsync(Ready)).Number!.Value;

    private static async Task<bool> CommitAsync(Guid number, MoveMarker marker)
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerMove(context).CommitAsync(number, marker, Later, CancellationToken.None);
    }

    private static async Task<bool> CatchUpAsync(Guid number)
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerMove(context).CatchUpAsync(number, Later, CancellationToken.None);
    }

    private static async Task<bool> AbortAsync(Guid number)
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerMove(context).AbortAsync(number, markerPresent: false, Later, CancellationToken.None);
    }

    private static async Task<OwnerMoveBack> TakeBackAsync(MoveMarker marker, bool setupCodeDeleted = true)
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerMove(context).TakeBackAsync(marker, () => setupCodeDeleted, Later, CancellationToken.None);
    }

    private static async Task ShouldRefuseAsync(OwnerMoveConditions conditions, OwnerMoveRefusal refusal)
    {
        var before = await ReadOwnerAsync();

        (await BeginAsync(conditions)).ShouldBe(new OwnerMoveBeginning(null, refusal));

        var after = await ReadOwnerAsync();
        (after.OwnDoorMark, after.MoveNumber, after.CredentialVersion).ShouldBe((before.OwnDoorMark, before.MoveNumber, before.CredentialVersion));
    }

    private async Task ShouldHaveMovedAsync(Guid number, long version)
    {
        var owner = await ReadOwnerAsync();
        (owner.OwnDoorMark, owner.MoveNumber, owner.CredentialVersion).ShouldBe((OwnDoorMarks.AtHouse, (Guid?)number, version));
        owner.PasswordHash.ShouldBeEmpty();
        (owner.ProtectedTotpSecret, owner.TotpLastStep, owner.TotpEnrolledUtc).ShouldBe(((string?)null, (long?)null, (DateTime?)null));
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerRecoveryCodes.CountAsync()).ShouldBe(0);
        (await RevokedAsync(_passwordSession)).ShouldNotBeNull();
        (await RevokedAsync(_passkeySession)).ShouldNotBeNull();
    }

    private static async Task<OwnerAccount> ReadOwnerAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerAccounts.AsNoTracking().SingleAsync();
    }

    private static async Task<DateTime?> RevokedAsync(Guid session)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.OwnerSessions.AsNoTracking().SingleAsync(row => row.Id == session)).RevokedUtc;
    }

    private static async Task<List<(Guid Number, OwnerMoveEnd Reason)>> UsedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.OwnerMovesUsed.AsNoTracking().ToListAsync()).Select(used => (used.Number, used.Reason)).ToList();
    }

    private static async Task UseUpAsync(Guid number, OwnerMoveEnd reason)
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerMovesUsed.Add(new OwnerMoveUsed { Number = number, UsedUtc = Now, Reason = reason });
        await context.SaveChangesAsync();
    }

    private static Task SeedWaitingLinkCodeAsync() => SeedLinkAsync(new AppLinkClient
    {
        Id = Guid.NewGuid(),
        Label = "move-test-waiting",
        State = AppLinkClientState.Waiting,
        CodeHash = new string('a', 64),
        ProtectedCodeSecret = "protected-code-secret",
        CodeExpiresUtc = Later.AddMinutes(10),
        AllowedSections = "ai-providers",
        CreatedUtc = Now,
    });

    private static Task SeedConnectedAppAsync() => SeedLinkAsync(new AppLinkClient
    {
        Id = Guid.NewGuid(),
        Label = "move-test-connected",
        State = AppLinkClientState.Active,
        TokenHash = new string('b', 64),
        ProtectedLinkKey = "protected-link-key",
        AllowedSections = "ai-providers",
        CreatedUtc = Now,
    });

    private static async Task SeedLinkAsync(AppLinkClient link)
    {
        await using var context = TestDatabase.CreateContext();
        context.Set<AppLinkClient>().Add(link);
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task The_owner_and_every_recovery_code_are_read_only_while_the_move_runs()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.OwnerRecoveryCodes.Add(new OwnerRecoveryCode
            {
                Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CodeHash = "owner-move-used-code-hash", CreatedUtc = Now, UsedUtc = Now,
            });
            await context.SaveChangesAsync();
        }

        (await ReadRunningAsync()).ShouldBeNull();
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);

        var read = (await ReadRunningAsync()).ShouldNotBeNull();
        read.Number.ShouldBe(number);
        read.Owner.PasswordHash.ShouldBe(Hash);
        read.RecoveryCodes.Count.ShouldBe(2);

        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, number);
        (await ReadRunningAsync()).ShouldBeNull();
    }

    private static async Task<RunningOwnerMove?> ReadRunningAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerMove(context).ReadRunningAsync(CancellationToken.None);
    }

    private async Task SeedOwnerAsync()
    {
        var password = NewSession(OwnerAuthMethod.PasswordTotp, Now);
        var passkey = NewSession(OwnerAuthMethod.Passkey, Now);
        (_passwordSession, _passkeySession) = (password.Id, passkey.Id);
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = Hash,
            CreatedUtc = Now,
            PasswordChangedUtc = Now,
            ProtectedTotpSecret = Secret,
            TotpLastStep = Step,
            TotpEnrolledUtc = Now,
        });
        context.OwnerRecoveryCodes.Add(new OwnerRecoveryCode
        {
            Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CodeHash = "owner-move-code-hash", CreatedUtc = Now,
        });
        context.OwnerPasskeys.Add(new OwnerPasskey
        {
            Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CredentialId = [1], PublicKey = [1], Label = "move-test-passkey", CreatedUtc = Now,
        });
        context.OwnerSessions.AddRange(password, passkey);
        await context.SaveChangesAsync();
    }

    private static OwnerSession NewSession(OwnerAuthMethod method, DateTime createdUtc) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = SingleRowIds.OwnerAccount,
        TokenHash = OwnerSessionTokens.New().Hash,
        AuthMethod = method,
        CreatedUtc = createdUtc,
        LastSeenUtc = createdUtc,
        AuthenticatedUtc = createdUtc,
        IdleExpiresUtc = createdUtc.AddHours(OwnerSessionDefaults.IdleHours),
        AbsoluteExpiresUtc = createdUtc.AddDays(OwnerSessionDefaults.AbsoluteDays),
    };
}
