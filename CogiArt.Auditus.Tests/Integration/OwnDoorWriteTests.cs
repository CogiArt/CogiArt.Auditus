// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The writes of a credential on the real database when the own door is closed after the owner row was read: the mark is set between
/// that read and the write, and then nothing is written, no session ends and the method answers false. The last test sets the mark in a
/// transaction that is still open when the write starts, so the write waits for the row and sees the mark.
/// </summary>
[TestFixture]
public class OwnDoorWriteTests
{
    private const string Mark = "closed";
    private const string Hash = "own-door-write-hash";
    private const string OtherHash = "own-door-write-other-hash";
    private const string Secret = "protected-secret";
    private const string OtherSecret = "other-protected-secret";
    private const long Step = 10;

    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = Now.AddMinutes(5);
    private static readonly TimeSpan Blocked = TimeSpan.FromMilliseconds(500);

    private Guid _codeId;
    private Guid _sessionId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _codeId = Guid.NewGuid();
        _sessionId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = Hash, CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        context.OwnerSessions.Add(new OwnerSession
        {
            Id = _sessionId,
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = OwnerSessionTokens.New().Hash,
            AuthMethod = OwnerAuthMethod.Password,
            CreatedUtc = Now,
            LastSeenUtc = Now,
            AuthenticatedUtc = Now,
            IdleExpiresUtc = Now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = Now.AddDays(OwnerSessionDefaults.AbsoluteDays),
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task A_password_change_writes_nothing()
    {
        var before = await CloseAfterReadAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordAsync(
                OtherHash, Later, _sessionId, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBeFalse();
        }

        await ShouldBeUnchangedAsync(before);
    }

    [Test]
    public async Task A_re_hash_of_the_password_writes_nothing()
    {
        var before = await CloseAfterReadAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordHashAsync(Hash, OtherHash, CancellationToken.None)).ShouldBeFalse();
        }

        await ShouldBeUnchangedAsync(before);
    }

    [Test]
    public async Task Switching_the_app_on_writes_nothing()
    {
        var before = await CloseAfterReadAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context).EnableTotpAsync(
                Secret, Step, Later, [NewCode()], _sessionId, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBeFalse();
        }

        await ShouldBeUnchangedAsync(before);
    }

    [Test]
    public async Task Switching_the_app_off_writes_nothing()
    {
        await EnableAsync();
        var before = await CloseAfterReadAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context).DisableTotpAsync(
                Later, _sessionId, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBeFalse();
        }

        await ShouldBeUnchangedAsync(before);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task New_recovery_codes_write_nothing(bool requireTotp)
    {
        await EnableAsync();
        var before = await CloseAfterReadAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context).ReplaceRecoveryCodesAsync(
                [NewCode()], requireTotp, _sessionId, await ActingSession.VersionAsync(), Later, CancellationToken.None)).ShouldBeFalse();
        }

        await ShouldBeUnchangedAsync(before);
    }

    [Test]
    public async Task A_used_time_step_and_a_used_recovery_code_are_not_remembered()
    {
        await EnableAsync();
        var before = await CloseAfterReadAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new OwnerSecondFactorRepository(context);
            (await repository.TryAcceptTotpStepAsync(Step + 1, CancellationToken.None)).ShouldBeFalse();
            (await repository.TryUseRecoveryCodeAsync(_codeId, Later, CancellationToken.None)).ShouldBeFalse();
        }

        await ShouldBeUnchangedAsync(before);
    }

    [Test]
    public async Task With_the_app_on_an_open_door_the_last_passkey_is_removed()
    {
        await EnableAsync();
        var id = await AddPasskeyAsync();

        (await RemovePasskeyAsync(id, await ActingSession.VersionAsync())).ShouldBe(PasskeyRemoval.Removed);
    }

    [Test]
    public async Task A_door_closed_after_the_row_was_read_keeps_the_last_passkey()
    {
        await EnableAsync();
        var id = await AddPasskeyAsync();
        var before = await CloseAfterReadAsync();

        (await RemovePasskeyAsync(id, await ActingSession.VersionAsync())).ShouldBe(PasskeyRemoval.LastWayIn);

        await ShouldStillHaveAsync(id);
        await ShouldBeUnchangedAsync(before);
    }

    [Test]
    public async Task An_app_removed_after_the_row_was_read_keeps_the_last_passkey()
    {
        await EnableAsync();
        var id = await AddPasskeyAsync();
        var read = await ActingSession.VersionAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context).DisableTotpAsync(Later, _sessionId, read, CancellationToken.None)).ShouldBeTrue();
        }

        await Should.ThrowAsync<AccessDataMovedException>(() => RemovePasskeyAsync(id, read));
        (await RemovePasskeyAsync(id, await ActingSession.VersionAsync())).ShouldBe(PasskeyRemoval.LastWayIn);

        await ShouldStillHaveAsync(id);
    }

    [Test]
    public async Task A_closed_door_still_removes_a_passkey_that_is_not_the_last_trusted_one()
    {
        var removed = await AddPasskeyAsync();
        var kept = await AddPasskeyAsync(2);
        await CloseAfterReadAsync();

        (await RemovePasskeyAsync(removed, await ActingSession.VersionAsync())).ShouldBe(PasskeyRemoval.Removed);

        await ShouldStillHaveAsync(kept);
    }

    [TestCase(OwnerAuthMethod.Password, false)]
    [TestCase(OwnerAuthMethod.PasswordTotp, false)]
    [TestCase(OwnerAuthMethod.PasswordRecoveryCode, false)]
    [TestCase(OwnerAuthMethod.Passkey, true)]
    public async Task A_mark_set_after_the_row_was_read_adds_only_a_passkey_session(OwnerAuthMethod method, bool added)
    {
        var read = await ActingSession.VersionAsync();
        await CloseAfterReadAsync();
        await using var context = TestDatabase.CreateContext();
        var before = await context.OwnerSessions.CountAsync();
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = OwnerSessionTokens.New().Hash,
            AuthMethod = method,
            CreatedUtc = Later,
            LastSeenUtc = Later,
            AuthenticatedUtc = Later,
            IdleExpiresUtc = Later.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = Later.AddDays(OwnerSessionDefaults.AbsoluteDays),
        };

        (await new OwnerSessionRepository(context).AddAsync(session, read, OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
            .ShouldBe(added);

        (await context.OwnerSessions.CountAsync()).ShouldBe(added ? before + 1 : before);
    }

    [TestCase(OwnDoorMarks.MoveRunning, false)]
    [TestCase(OwnDoorMarks.AtHouse, true)]
    public async Task A_move_that_began_after_the_row_was_read_opens_no_passkey_session(string mark, bool added)
    {
        var read = await ActingSession.VersionAsync();
        await OwnerMoveMark.SetAsync(mark, Guid.NewGuid());
        await using var context = TestDatabase.CreateContext();
        var before = await context.OwnerSessions.CountAsync();
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = OwnerSessionTokens.New().Hash,
            AuthMethod = OwnerAuthMethod.Passkey,
            CreatedUtc = Later,
            LastSeenUtc = Later,
            AuthenticatedUtc = Later,
            IdleExpiresUtc = Later.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = Later.AddDays(OwnerSessionDefaults.AbsoluteDays),
        };

        (await new OwnerSessionRepository(context).AddAsync(session, read, OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
            .ShouldBe(added);

        (await context.OwnerSessions.CountAsync()).ShouldBe(added ? before + 1 : before);
    }

    [TestCase(OwnDoorMarks.MoveRunning, PasskeyRemoval.MoveRunning)]
    [TestCase(OwnDoorMarks.AtHouse, PasskeyRemoval.Removed)]
    public async Task A_running_move_removes_no_passkey(string mark, PasskeyRemoval expected)
    {
        var id = await AddPasskeyAsync();
        await AddPasskeyAsync(2);
        await OwnerMoveMark.SetAsync(mark, Guid.NewGuid());
        var before = await StateAsync();

        (await RemovePasskeyAsync(id, await ActingSession.VersionAsync())).ShouldBe(expected);

        if (expected == PasskeyRemoval.MoveRunning)
        {
            await ShouldStillHaveAsync(id);
            await ShouldBeUnchangedAsync(before);
        }
    }

    [TestCase(OwnDoorMarks.MoveRunning, PasskeyResult.MoveRunning)]
    [TestCase(OwnDoorMarks.AtHouse, PasskeyResult.Done)]
    public async Task A_running_move_adds_no_passkey(string mark, PasskeyResult expected)
    {
        await OwnerMoveMark.SetAsync(mark, Guid.NewGuid());
        await using var context = TestDatabase.CreateContext();
        var passkey = new OwnerPasskey
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            CredentialId = [3],
            PublicKey = [3],
            Label = "test passkey",
            CreatedUtc = Later,
        };

        (await new OwnerPasskeyRepository(context).AddAsync(
                passkey, PasskeyDefaults.MaxPasskeys, _sessionId, await ActingSession.VersionAsync(), CancellationToken.None))
            .ShouldBe(expected);

        (await context.OwnerPasskeys.CountAsync()).ShouldBe(expected == PasskeyResult.Done ? 1 : 0);
    }

    [TestCase(false, false)]
    [TestCase(true, true)]
    public async Task A_closed_door_renews_a_session_only_for_a_passkey(bool byPasskey, bool renewed)
    {
        await CloseAfterReadAsync();
        await using var context = TestDatabase.CreateContext();
        var active = await context.OwnerSessions.AsNoTracking().SingleAsync(session => session.Id == _sessionId);
        var at = active.LastSeenUtc.AddMinutes(1);

        (await new OwnerSessionRepository(context).RenewAuthenticationAsync(_sessionId, at, byPasskey, CancellationToken.None))
            .ShouldBe(renewed);

        var stored = await context.OwnerSessions.AsNoTracking().SingleAsync(session => session.Id == _sessionId);
        stored.AuthenticatedUtc.ShouldBe(renewed ? at : active.AuthenticatedUtc);
    }

    [Test]
    public async Task A_password_change_that_waits_for_the_row_sees_the_mark()
    {
        var read = await ActingSession.VersionAsync();
        await using var closing = TestDatabase.CreateContext();
        await using var transaction = await closing.Database.BeginTransactionAsync();
        await closing.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {Mark}");
        await using var context = TestDatabase.CreateContext();

        var change = new OwnerAccountRepository(context).SavePasswordAsync(OtherHash, Later, _sessionId, read, CancellationToken.None);
        (await Task.WhenAny(change, Task.Delay(Blocked))).ShouldNotBe(change);
        await transaction.CommitAsync();

        (await change).ShouldBeFalse();
        (await ReadAsync()).PasswordHash.ShouldBe(Hash);
    }

    private async Task<string> CloseAfterReadAsync()
    {
        var before = await StateAsync();
        await using var context = TestDatabase.CreateContext();
        var read = await new OwnerAccountRepository(context).FindAsync(CancellationToken.None);
        OwnDoor.IsOpen(read!).ShouldBeTrue();
        await context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {Mark}");
        return before;
    }

    private static async Task ShouldBeUnchangedAsync(string before) => (await StateAsync()).ShouldBe(before);

    private static async Task<string> StateAsync()
    {
        var owner = await ReadAsync();
        await using var context = TestDatabase.CreateContext();
        var codes = await context.OwnerRecoveryCodes.AsNoTracking().OrderBy(code => code.Id).ToListAsync();
        var sessions = await context.OwnerSessions.AsNoTracking().OrderBy(session => session.Id).ToListAsync();
        return string.Join('|',
            owner.PasswordHash, owner.PasswordChangedUtc, owner.CredentialVersion, owner.ProtectedTotpSecret, owner.TotpLastStep,
            owner.TotpEnrolledUtc,
            string.Join(',', codes.Select(code => $"{code.Id}:{code.CodeHash}:{code.UsedUtc}")),
            string.Join(',', sessions.Select(session => $"{session.Id}:{session.RevokedUtc}:{session.AuthMethod}")));
    }

    private static async Task<OwnerAccount> ReadAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerAccounts.AsNoTracking().SingleAsync();
    }

    private async Task EnableAsync()
    {
        var code = NewCode();
        code.Id = _codeId;
        await using var context = TestDatabase.CreateContext();
        (await new OwnerSecondFactorRepository(context).EnableTotpAsync(
            OtherSecret, Step, Now, [code], _sessionId, await ActingSession.VersionAsync(), CancellationToken.None)).ShouldBeTrue();
    }

    private static async Task<Guid> AddPasskeyAsync(byte credential = 1)
    {
        var passkey = new OwnerPasskey
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            CredentialId = [credential],
            PublicKey = [credential],
            Label = "test passkey",
            CreatedUtc = Now,
        };
        await using var context = TestDatabase.CreateContext();
        context.OwnerPasskeys.Add(passkey);
        await context.SaveChangesAsync();
        return passkey.Id;
    }

    private async Task<PasskeyRemoval> RemovePasskeyAsync(Guid id, long readVersion)
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerPasskeyRepository(context).RemoveAsync(id, Later, _sessionId, readVersion, CancellationToken.None);
    }

    private static async Task ShouldStillHaveAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerPasskeys.AnyAsync(passkey => passkey.Id == id)).ShouldBeTrue();
    }

    private static OwnerRecoveryCode NewCode() => new()
    {
        Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CodeHash = Guid.NewGuid().ToString("N"), CreatedUtc = Now,
    };
}
