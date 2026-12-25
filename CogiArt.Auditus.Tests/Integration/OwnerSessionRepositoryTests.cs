// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The owner sessions on the real database: only the hash of a session id is stored, a sign-in that read the earlier credential
/// version adds nothing once a change that ends sign-ins holds the owner row and commits, or after it committed (password change,
/// authenticator switched on or off, passkey removed, also by a cancel of the recovery way, sign out everywhere), while a re-hash and new recovery codes let it through, the sweep deletes only rows that ended before the cut-off, the
/// database refuses unknown device names and a hash that is not lower-case hex, and removing the owner removes its sessions. A session
/// restricted to the recovery way evicts only restricted sessions and is refused when every place is taken by an unrestricted one. A
/// derived session (opened by a sign-in at another app) has its own way in: it evicts only derived sessions, never an own one, needs no
/// open own door and ends with the credential version like any other.
/// </summary>
[TestFixture]
public class OwnerSessionRepositoryTests
{
    private const string FirstHash = "password-hash-one";
    private const string SecondHash = "password-hash-two";
    private const string ProtectedSecret = "protected-secret";
    private const string CheckViolation = "23514";
    private const int WaitForLockMilliseconds = 300;
    private const int UnknownDeviceValue = 99;

    private static readonly DateTime Now = new(2026, 12, 5, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = FirstHash, CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task Only_the_hash_of_the_session_id_is_stored_and_it_finds_the_session()
    {
        var token = OwnerSessionTokens.New();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).AddAsync(NewSession(token.Hash, Now), await ReadVersionAsync(), OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
                .ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        var raw = await check.Database.SqlQueryRaw<string>("SELECT token_hash AS \"Value\" FROM owner_session").SingleAsync();
        raw.ShouldBe(token.Hash);
        raw.ShouldNotContain(token.PlainToken);
        (await new OwnerSessionRepository(check).FindActiveByHashAsync(OwnerSessionTokens.Hash(token.PlainToken), Now, CancellationToken.None))
            .ShouldNotBeNull();
    }

    [Test]
    public async Task A_sign_in_that_read_the_earlier_version_adds_nothing_once_a_change_holding_the_row_commits()
    {
        var read = await ReadVersionAsync();
        await using var changer = TestDatabase.CreateContext();
        await using var transaction = await changer.Database.BeginTransactionAsync();
        await changer.OwnerAccounts.ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1));

        await using var signer = TestDatabase.CreateContext();
        var adding = new OwnerSessionRepository(signer)
            .AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now), read, OwnerSessionDefaults.MaxActive, null, CancellationToken.None);
        await Task.Delay(WaitForLockMilliseconds);
        adding.IsCompleted.ShouldBeFalse();
        await transaction.CommitAsync();

        (await adding).ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_password_change_revokes_every_other_session_and_keeps_the_one_that_made_it()
    {
        var kept = NewSession(OwnerSessionTokens.New().Hash, Now);
        var other = NewSession(OwnerSessionTokens.New().Hash, Now);
        await AddAsync(kept);
        await AddAsync(other);

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordAsync(SecondHash, Now, kept.Id, await ReadVersionAsync(), CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.SingleAsync(session => session.Id == kept.Id)).RevokedUtc.ShouldBeNull();
        (await check.OwnerSessions.SingleAsync(session => session.Id == other.Id)).RevokedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task A_sign_in_that_read_before_a_password_change_opens_no_session()
    {
        var read = await ReadVersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordAsync(SecondHash, Now, await ActingSession.SeedAsync(Now), read, CancellationToken.None)).ShouldBeTrue();
        }

        await ShouldOpenNothingAsync(read);
    }

    [Test]
    public async Task A_sign_in_that_read_before_signing_out_everywhere_opens_no_session()
    {
        var read = await ReadVersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerSessionRepository(context).RevokeAllAsync(Now, CancellationToken.None);
        }

        await ShouldOpenNothingAsync(read);
    }

    [Test]
    public async Task A_sign_in_that_read_before_the_authenticator_was_switched_on_opens_no_session()
    {
        var read = await ReadVersionAsync();
        await EnableTotpAsync();

        await ShouldOpenNothingAsync(read);
    }

    [Test]
    public async Task A_sign_in_that_read_before_the_authenticator_was_switched_off_opens_no_session()
    {
        await EnableTotpAsync();
        var read = await ReadVersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context).DisableTotpAsync(Now, await ActingSession.SeedAsync(Now), read, CancellationToken.None)).ShouldBeTrue();
        }

        await ShouldOpenNothingAsync(read);
    }

    [Test]
    public async Task A_sign_in_that_read_before_a_passkey_was_removed_opens_no_session()
    {
        var removed = NewPasskey(1);
        await InsertPasskeysAsync(removed, NewPasskey(2));
        var read = await ReadVersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerPasskeyRepository(context).RemoveAsync(removed.Id, Now, await ActingSession.SeedAsync(Now), read, CancellationToken.None))
                .ShouldBe(PasskeyRemoval.Removed);
        }

        await ShouldOpenNothingAsync(read);
    }

    [TestCase(PasskeyRemoval.NotFound)]
    [TestCase(PasskeyRemoval.LastWayIn)]
    public async Task A_removal_that_removes_nothing_leaves_the_version(PasskeyRemoval expected)
    {
        var only = NewPasskey(1);
        await InsertPasskeysAsync(only);
        var read = await ReadVersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            var id = expected == PasskeyRemoval.NotFound ? Guid.NewGuid() : only.Id;
            (await new OwnerPasskeyRepository(context).RemoveAsync(id, Now, await ActingSession.SeedAsync(Now), read, CancellationToken.None))
                .ShouldBe(expected);
        }

        (await ReadVersionAsync()).ShouldBe(read);
    }

    [Test]
    public async Task A_sign_in_that_read_before_a_cancel_removed_a_waiting_passkey_opens_no_session()
    {
        await InsertPasskeysAsync(NewWaitingPasskey());
        var read = await ReadVersionAsync();
        await CancelRecoveryWayAsync(null);

        await ShouldOpenNothingAsync(read);
    }

    [Test]
    public async Task A_cancel_that_removes_a_waiting_passkey_keeps_the_session_that_cancels_it()
    {
        var cancelling = NewSession(OwnerSessionTokens.New().Hash, Now);
        await AddAsync(cancelling);
        await InsertPasskeysAsync(NewWaitingPasskey());
        var read = await ReadVersionAsync();

        await CancelRecoveryWayAsync(cancelling.Id);

        (await ReadVersionAsync()).ShouldBe(read + 1);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.SingleAsync()).RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_cancel_the_owner_asks_for_raises_the_version_also_with_nothing_to_cancel()
    {
        var read = await ReadVersionAsync();

        await CancelRecoveryWayAsync(null);

        (await ReadVersionAsync()).ShouldBe(read + 1);
    }

    [Test]
    public async Task A_cancel_by_a_sign_in_that_ends_nothing_leaves_the_version()
    {
        var cancelling = NewSession(OwnerSessionTokens.New().Hash, Now);
        await AddAsync(cancelling);
        await InsertPasskeysAsync(NewPasskey(1));
        var read = await ReadVersionAsync();

        await CancelRecoveryWayAsync(cancelling.Id);

        (await ReadVersionAsync()).ShouldBe(read);
    }

    [Test]
    public async Task A_cancel_by_a_sign_in_that_ends_an_announced_change_raises_the_version()
    {
        var restricted = NewSession(OwnerSessionTokens.New().Hash, Now);
        restricted.RecoveryRestricted = true;
        await AddAsync(restricted);
        await using (var context = TestDatabase.CreateContext())
        {
            (await new PendingSecurityChangeRepository(context).AnnounceAsync(
                SignInEventKind.PasswordChange, Guid.Empty, restricted.Id, Now, CancellationToken.None)).ShouldNotBeNull();
            await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, Now));
        }

        var read = await ReadVersionAsync();

        await CancelRecoveryWayAsync(await ActingSession.SeedAsync(Now));

        (await ReadVersionAsync()).ShouldBe(read + 1);
    }

    [Test]
    public async Task A_cancel_by_a_sign_in_that_ends_a_restricted_session_raises_the_version()
    {
        var restricted = NewSession(OwnerSessionTokens.New().Hash, Now);
        restricted.RecoveryRestricted = true;
        await AddAsync(restricted);
        var cancelling = NewSession(OwnerSessionTokens.New().Hash, Now);
        await AddAsync(cancelling);
        var read = await ReadVersionAsync();

        await CancelRecoveryWayAsync(cancelling.Id);

        (await ReadVersionAsync()).ShouldBe(read + 1);
    }

    [Test]
    public async Task A_sign_in_that_read_before_a_rehash_opens_its_session()
    {
        var read = await ReadVersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordHashAsync(FirstHash, SecondHash, CancellationToken.None)).ShouldBeTrue();
        }

        await using var signer = TestDatabase.CreateContext();
        (await new OwnerSessionRepository(signer)
                .AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now), read, OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
            .ShouldBeTrue();
    }

    [Test]
    public async Task A_sign_in_that_read_before_new_recovery_codes_opens_no_session()
    {
        var read = await ReadVersionAsync();
        var acting = await ActingSession.SeedAsync(Now);
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context)
                .ReplaceRecoveryCodesAsync([], false, acting, read, Now, CancellationToken.None)).ShouldBeTrue();
        }

        await using var signer = TestDatabase.CreateContext();
        (await new OwnerSessionRepository(signer)
                .AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now), read, OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
            .ShouldBeFalse();
    }

    [Test]
    public async Task New_recovery_codes_raise_the_version_and_end_no_session()
    {
        var acting = await ActingSession.SeedAsync(Now);
        await ActingSession.SeedAsync(Now);
        var read = await ReadVersionAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context)
                .ReplaceRecoveryCodesAsync([], false, acting, read, Now, CancellationToken.None)).ShouldBeTrue();
        }

        (await ReadVersionAsync()).ShouldBe(read + 1);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync(OwnerSession.ActiveAt(Now))).ShouldBe(2);
    }

    [Test]
    public async Task The_sweep_deletes_only_sessions_that_ended_before_the_cutoff()
    {
        var cutoff = Now.AddDays(-OwnerSessionDefaults.RetentionDays);
        var revokedLongAgo = NewSession(OwnerSessionTokens.New().Hash, cutoff.AddDays(-1));
        revokedLongAgo.RevokedUtc = cutoff.AddDays(-1);
        var idleLongAgo = NewSession(OwnerSessionTokens.New().Hash, cutoff.AddDays(-OwnerSessionDefaults.AbsoluteDays));
        var revokedRecently = NewSession(OwnerSessionTokens.New().Hash, cutoff.AddDays(-1));
        revokedRecently.RevokedUtc = cutoff.AddDays(1);
        var active = NewSession(OwnerSessionTokens.New().Hash, Now);
        await InsertAsync(revokedLongAgo, idleLongAgo, revokedRecently, active);

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).DeleteEndedBeforeAsync(cutoff, CancellationToken.None)).ShouldBe(2);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.Select(session => session.Id).ToListAsync()).ShouldBe([revokedRecently.Id, active.Id], ignoreOrder: true);
    }

    [Test]
    public async Task Removing_the_owner_removes_its_sessions()
    {
        await AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now));

        await TestDatabase.RemoveOwnerAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
    }

    [TestCase("device_platform")]
    [TestCase("device_browser")]
    [TestCase("auth_method")]
    public async Task The_database_refuses_a_value_outside_the_closed_vocabulary(string column)
    {
        await AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now));
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync($"UPDATE owner_session SET {column} = {UnknownDeviceValue}"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_database_refuses_a_token_hash_that_is_not_lower_case_hex()
    {
        await AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now));
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync("UPDATE owner_session SET token_hash = upper(token_hash)"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task A_restricted_sign_in_evicts_only_restricted_sessions()
    {
        const int maxActive = 3;
        var owner = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-3));
        var stranger = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-1));
        stranger.RecoveryRestricted = true;
        var older = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2));
        await InsertAsync(owner, stranger, older);
        var restricted = NewSession(OwnerSessionTokens.New().Hash, Now);
        restricted.RecoveryRestricted = true;

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).AddAsync(restricted, await ReadVersionAsync(), maxActive, null, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.Where(session => session.RevokedUtc != null).Select(session => session.Id).ToListAsync()).ShouldBe([stranger.Id]);
    }

    [Test]
    public async Task A_restricted_sign_in_is_refused_when_every_place_is_taken_by_an_unrestricted_session()
    {
        const int maxActive = 2;
        var first = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2));
        var second = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-1));
        await InsertAsync(first, second);
        var restricted = NewSession(OwnerSessionTokens.New().Hash, Now);
        restricted.RecoveryRestricted = true;

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).AddAsync(restricted, await ReadVersionAsync(), maxActive, null, CancellationToken.None)).ShouldBeFalse();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(2);
        (await check.OwnerSessions.CountAsync(session => session.RevokedUtc != null)).ShouldBe(0);
    }

    [Test]
    public async Task A_derived_session_evicts_only_the_longest_unused_derived_one()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        const int maxActive = 4;
        var own = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-4));
        var older = NewDerivedSession(Now.AddMinutes(-3));
        var newer = NewDerivedSession(Now.AddMinutes(-2));
        var otherOwn = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-1));
        await InsertAsync(own, older, newer, otherOwn);

        (await AddDerivedAsync(NewDerivedSession(Now), await ReadVersionAsync(), maxActive)).ShouldBeTrue();

        (await RevokedAsync()).ShouldBe([older.Id]);
    }

    [Test]
    public async Task A_derived_session_is_refused_when_own_sessions_take_every_place()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        const int maxActive = 2;
        await InsertAsync(
            NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2)), NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-1)));

        (await AddDerivedAsync(NewDerivedSession(Now), await ReadVersionAsync(), maxActive)).ShouldBeFalse();

        (await RevokedAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(maxActive);
    }

    [Test]
    public async Task A_restricted_derived_session_evicts_only_restricted_derived_ones()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        const int maxActive = 3;
        var derived = NewDerivedSession(Now.AddMinutes(-3));
        var ownRestricted = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2));
        ownRestricted.RecoveryRestricted = true;
        var derivedRestricted = NewDerivedSession(Now.AddMinutes(-1), restricted: true);
        await InsertAsync(derived, ownRestricted, derivedRestricted);

        (await AddDerivedAsync(NewDerivedSession(Now, restricted: true), await ReadVersionAsync(), maxActive)).ShouldBeTrue();
        (await RevokedAsync()).ShouldBe([derivedRestricted.Id]);

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync(session => session.RevokedUtc == null && session.RecoveryRestricted)).ShouldBe(2);
    }

    [TestCase(null, false)]
    [TestCase(OwnDoorMarks.MoveRunning, false)]
    [TestCase("a value this version does not know", false)]
    [TestCase(OwnDoorMarks.AtHouse, true)]
    public async Task A_derived_session_opens_only_once_the_sign_in_was_handed_over(string? mark, bool opens)
    {
        await OwnerMoveMark.SetAsync(mark);

        (await AddDerivedAsync(NewDerivedSession(Now), await ReadVersionAsync(), OwnerSessionDefaults.MaxActive)).ShouldBe(opens);
        (await AddDerivedAsync(NewDerivedSession(Now, restricted: true), await ReadVersionAsync(), OwnerSessionDefaults.MaxActive))
            .ShouldBe(opens);

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(opens ? 2 : 0);
    }

    [TestCase(null, false)]
    [TestCase(OwnDoorMarks.MoveRunning, false)]
    [TestCase("a value this version does not know", false)]
    [TestCase(OwnDoorMarks.AtHouse, true)]
    public async Task The_session_of_an_emergency_link_opens_only_once_the_sign_in_was_handed_over(string? mark, bool opens)
    {
        await OwnerMoveMark.SetAsync(mark);
        var session = NewDerivedSession(Now, restricted: true);
        session.AuthMethod = OwnerAuthMethod.EmergencyLink;

        await using var context = TestDatabase.CreateContext();
        (await new OwnerSessionRepository(context).AddEmergencyAsync(session, await ReadVersionAsync(), CancellationToken.None))
            .ShouldBe(opens);

        (await context.OwnerSessions.CountAsync()).ShouldBe(opens ? 1 : 0);
    }

    [Test]
    public async Task Signing_out_everywhere_ends_derived_sessions_and_the_emergency_links_without_a_sign_off()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        var version = await ReadVersionAsync();
        var derived = NewDerivedSession(Now);
        (await AddDerivedAsync(derived, version, OwnerSessionDefaults.MaxActive)).ShouldBeTrue();
        await HouseSignInRows.SeedAsync(derived.Id, Now);
        await EmergencyLinkSeed.SeedAsync(Now.AddMinutes(-1));

        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerSessionRepository(context).RevokeAllAsync(Now, CancellationToken.None);
        }

        await EmergencyLinkSeed.ShouldAllBeEndedAsync(Now);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync(session => session.RevokedUtc == null)).ShouldBe(0);
        (await check.Set<SignInPendingSignOff>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_derived_sign_in_that_read_before_signing_out_everywhere_opens_no_session()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        var read = await ReadVersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerSessionRepository(context).RevokeAllAsync(Now, CancellationToken.None);
        }

        (await AddDerivedAsync(NewDerivedSession(Now), read, OwnerSessionDefaults.MaxActive)).ShouldBeFalse();

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Neither_way_of_opening_takes_a_session_of_the_other()
    {
        var version = await ReadVersionAsync();
        await using var context = TestDatabase.CreateContext();
        var repository = new OwnerSessionRepository(context);

        await Should.ThrowAsync<ArgumentException>(() =>
            repository.AddAsync(NewDerivedSession(Now), version, OwnerSessionDefaults.MaxActive, null, CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(() =>
            repository.AddDerivedAsync(NewSession(OwnerSessionTokens.New().Hash, Now), version, OwnerSessionDefaults.MaxActive, CancellationToken.None));

        (await context.OwnerSessions.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Ending_the_derived_sessions_up_to_a_moment_leaves_own_ones_and_those_opened_later()
    {
        var own = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-3));
        var earlier = NewDerivedSession(Now.AddMinutes(-3));
        var earlierRestricted = NewDerivedSession(Now.AddMinutes(-3), restricted: true);
        var atThatMoment = NewDerivedSession(Now.AddMinutes(-2));
        var later = NewDerivedSession(Now.AddMinutes(-1));
        await InsertAsync(own, earlier, earlierRestricted, atThatMoment, later);
        var version = await ReadVersionAsync();

        (await EndDerivedOpenedUntilAsync(Now.AddMinutes(-2))).ShouldBe(3);

        (await RevokedAsync()).ShouldBe([earlier.Id, earlierRestricted.Id, atThatMoment.Id], ignoreOrder: true);
        (await ReadVersionAsync()).ShouldBe(version);
    }

    [Test]
    public async Task Ending_the_own_sessions_up_to_a_moment_leaves_derived_ones_emergency_ones_and_those_opened_later()
    {
        var earlier = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-3));
        var passkey = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2));
        passkey.AuthMethod = OwnerAuthMethod.Passkey;
        var emergency = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-3));
        var derived = NewDerivedSession(Now.AddMinutes(-3));
        var later = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-1));
        await InsertAsync(earlier, passkey, emergency, derived, later);
        await InsertEmergencyLinkAsync(emergency.Id);
        var version = await ReadVersionAsync();

        await using var context = TestDatabase.CreateContext();
        (await new OwnerSessionRepository(context).EndOwnOpenedUntilAsync(Now.AddMinutes(-2), Now, CancellationToken.None)).ShouldBe(2);

        (await RevokedAsync()).ShouldBe([earlier.Id, passkey.Id], ignoreOrder: true);
        (await ReadVersionAsync()).ShouldBe(version);
    }

    [Test]
    public async Task Revoking_a_derived_session_never_takes_an_own_one()
    {
        var own = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2));
        var derived = NewDerivedSession(Now.AddMinutes(-2));
        await InsertAsync(own, derived);
        await using var context = TestDatabase.CreateContext();
        var repository = new OwnerSessionRepository(context);

        (await repository.RevokeDerivedAsync(own.Id, Now, CancellationToken.None)).ShouldBeFalse();
        (await repository.RevokeDerivedAsync(derived.Id, Now, CancellationToken.None)).ShouldBeTrue();

        (await repository.IsActiveAsync(own.Id, Now, CancellationToken.None)).ShouldBeTrue();
        (await repository.IsActiveAsync(derived.Id, Now, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task Ending_the_derived_sessions_leaves_the_session_of_an_emergency_link()
    {
        var derived = NewDerivedSession(Now.AddMinutes(-2));
        var emergency = NewDerivedSession(Now.AddMinutes(-2), restricted: true);
        await InsertAsync(derived, emergency);
        await InsertEmergencyLinkAsync(emergency.Id);

        (await EndDerivedOpenedUntilAsync(Now)).ShouldBe(1);

        (await RevokedAsync()).ShouldBe([derived.Id]);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Waiting_link_codes_go_only_when_a_derived_session_was_ended(bool derived)
    {
        await InsertAsync(derived ? NewDerivedSession(Now.AddMinutes(-2)) : NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2)));
        await using var context = TestDatabase.CreateContext();
        context.Add(new AppLinkClient
        {
            Id = Guid.NewGuid(), Label = "waiting app", State = AppLinkClientState.Waiting, CodeHash = OwnerSessionTokens.New().Hash,
            CreatedUtc = Now, CodeExpiresUtc = Now.AddMinutes(5),
        });
        await context.SaveChangesAsync();

        await EndDerivedOpenedUntilAsync(Now);

        (await context.Set<AppLinkClient>().CountAsync()).ShouldBe(derived ? 0 : 1);
    }

    private static async Task<int> EndDerivedOpenedUntilAsync(DateTime until)
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerSessionRepository(context).EndDerivedOpenedUntilAsync(until, Now, CancellationToken.None);
    }

    private static async Task InsertEmergencyLinkAsync(Guid sessionId)
    {
        await using var context = TestDatabase.CreateContext();
        context.Add(new EmergencyLink
        {
            Id = Guid.NewGuid(), ValueHash = "emergency-link-hash", CreatedUtc = Now.AddMinutes(-3), ExpiresUtc = Now.AddMinutes(3),
            UsedUtc = Now.AddMinutes(-2), SessionId = sessionId,
        });
        await context.SaveChangesAsync();
    }

    private static OwnerSession NewDerivedSession(DateTime created, bool restricted = false)
    {
        var session = NewSession(OwnerSessionTokens.New().Hash, created);
        session.AuthMethod = OwnerAuthMethod.House;
        session.AuthenticatedUtc = OwnerSession.NeverProvenUtc;
        session.RecoveryRestricted = restricted;
        return session;
    }

    private static async Task<bool> AddDerivedAsync(OwnerSession session, long readVersion, int maxActive)
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerSessionRepository(context).AddDerivedAsync(session, readVersion, maxActive, CancellationToken.None);
    }

    private static async Task<List<Guid>> RevokedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerSessions.Where(session => session.RevokedUtc != null).Select(session => session.Id).ToListAsync();
    }

    private static OwnerSession NewSession(string tokenHash, DateTime created) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = SingleRowIds.OwnerAccount,
        TokenHash = tokenHash,
        AuthMethod = OwnerAuthMethod.Password,
        CreatedUtc = created,
        LastSeenUtc = created,
        AuthenticatedUtc = created,
        IdleExpiresUtc = created.AddHours(OwnerSessionDefaults.IdleHours),
        AbsoluteExpiresUtc = created.AddDays(OwnerSessionDefaults.AbsoluteDays),
        DevicePlatform = DevicePlatform.Windows,
        DeviceBrowser = DeviceBrowser.Edge,
    };

    private static async Task<long> ReadVersionAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await new OwnerAccountRepository(context).FindAsync(CancellationToken.None))!.CredentialVersion;
    }

    private static async Task ShouldOpenNothingAsync(long readVersion)
    {
        await using var context = TestDatabase.CreateContext();
        var before = await context.OwnerSessions.CountAsync();
        (await new OwnerSessionRepository(context)
                .AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now), readVersion, OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
            .ShouldBeFalse();
        (await context.OwnerSessions.CountAsync()).ShouldBe(before);
    }

    private static async Task EnableTotpAsync()
    {
        await using var context = TestDatabase.CreateContext();
        (await new OwnerSecondFactorRepository(context).EnableTotpAsync(ProtectedSecret, 1, Now, [], await ActingSession.SeedAsync(Now), await ReadVersionAsync(),
            CancellationToken.None))
            .ShouldBeTrue();
    }

    private static OwnerPasskey NewPasskey(byte credential) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = SingleRowIds.OwnerAccount,
        CredentialId = [credential],
        PublicKey = [credential],
        Label = "test passkey",
        CreatedUtc = Now,
    };

    private static OwnerPasskey NewWaitingPasskey()
    {
        var passkey = NewPasskey(1);
        passkey.UntrustedUntilUtc = Now.AddHours(RecoveryRestrictionDefaults.WaitHours);
        return passkey;
    }

    private static async Task CancelRecoveryWayAsync(Guid? noticeSessionId)
    {
        await using var context = TestDatabase.CreateContext();
        await new PendingSecurityChangeRepository(context).CancelAllAsync(Now, noticeSessionId, noticeSessionId is null, CancellationToken.None);
    }

    private static async Task InsertPasskeysAsync(params OwnerPasskey[] passkeys)
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerPasskeys.AddRange(passkeys);
        await context.SaveChangesAsync();
    }

    private static async Task AddAsync(OwnerSession session)
    {
        await using var context = TestDatabase.CreateContext();
        (await new OwnerSessionRepository(context).AddAsync(session, await ReadVersionAsync(), OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
            .ShouldBeTrue();
    }

    private static async Task InsertAsync(params OwnerSession[] sessions)
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerSessions.AddRange(sessions);
        await context.SaveChangesAsync();
    }
}
