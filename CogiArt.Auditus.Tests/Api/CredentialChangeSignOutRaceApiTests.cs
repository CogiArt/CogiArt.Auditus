// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// "Sign out everywhere" next to a change of the password, the authenticator app or the recovery codes on the real application: the sign-out wins, the change
/// writes nothing and is answered like a request without a session.
/// </summary>
[TestFixture]
public class CredentialChangeSignOutRaceApiTests
{
    private const string SetupPath = "/api/session/setup";
    private const string PasswordPath = "/api/session/password";
    private const string DevicesPath = "/api/session/devices";
    private const string EnrolmentPath = "/api/session/totp/enrolment";
    private const string ConfirmPath = "/api/session/totp";
    private const string DisablePath = "/api/session/totp/disable";
    private const string RecoveryCodesPath = "/api/session/recovery-codes";
    private const string Password = "sign-out-race-password-6d1a";
    private const string NewPassword = "sign-out-race-new-password-9c4f";

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    private AdjustableTimeProvider _time = null!;
    private AuditusApiFactory _factory = null!;
    private HttpClient _owner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _time = new AdjustableTimeProvider(Start);
        _factory = new AuditusApiFactory(services => services.AddSingleton<TimeProvider>(_time));
        _owner = _factory.CreateGuardedClient();
        (await _owner.PostAsync(SetupPath, JsonContent.Create(new { password = Password }))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TearDown]
    public async Task TearDown()
    {
        _owner.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task A_password_change_next_to_signing_out_everywhere_writes_nothing()
    {
        var before = await ReadOwnerAsync();

        var response = await RaceAsync(
            () => _owner.PostAsync(PasswordPath, JsonContent.Create(new { currentPassword = Password, newPassword = NewPassword })));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var after = await ReadOwnerAsync();
        after.PasswordHash.ShouldBe(before.PasswordHash);
        after.CredentialVersion.ShouldBe(before.CredentialVersion + 1);
    }

    [Test]
    public async Task Switching_the_authenticator_on_next_to_signing_out_everywhere_writes_nothing()
    {
        var secret = await StartEnrolmentAsync();

        var response = await RaceAsync(() => _owner.PostAsync(ConfirmPath, JsonContent.Create(new { code = CodeAt(secret) })));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ReadOwnerAsync()).HasTotp.ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerRecoveryCodes.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Switching_the_authenticator_off_next_to_signing_out_everywhere_writes_nothing()
    {
        var secret = await StartEnrolmentAsync();
        (await _owner.PostAsync(ConfirmPath, JsonContent.Create(new { code = CodeAt(secret) }))).StatusCode.ShouldBe(HttpStatusCode.OK);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));

        var response = await RaceAsync(() => _owner.PostAsync(DisablePath, JsonContent.Create(new { code = CodeAt(secret) })));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ReadOwnerAsync()).HasTotp.ShouldBeTrue();
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerRecoveryCodes.CountAsync()).ShouldBe(RecoveryCodeDefaults.Count);
    }

    [Test]
    public async Task New_recovery_codes_next_to_signing_out_everywhere_write_nothing()
    {
        var secret = await StartEnrolmentAsync();
        (await _owner.PostAsync(ConfirmPath, JsonContent.Create(new { code = CodeAt(secret) }))).StatusCode.ShouldBe(HttpStatusCode.OK);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        var before = await CodeHashesAsync();

        var response = await RaceAsync(() => _owner.PostAsync(RecoveryCodesPath, JsonContent.Create(new { currentCode = CodeAt(secret) })));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await CodeHashesAsync()).ShouldBe(before);
    }

    private static async Task<List<string>> CodeHashesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerRecoveryCodes.Select(code => code.CodeHash).OrderBy(hash => hash).ToListAsync();
    }

    [Test]
    public async Task A_password_change_next_to_another_change_of_the_access_data_is_answered_as_a_conflict_and_keeps_the_session()
    {
        var before = await ReadOwnerAsync();

        var response = await SignOutEverywhereRace.RunHeldAsync(
            MoveCredentialVersionAsync,
            () => _owner.PostAsync(PasswordPath, JsonContent.Create(new { currentPassword = Password, newPassword = NewPassword })));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        problem.GetProperty(ProblemCodes.Member).GetString().ShouldBe(ProblemCodes.AccessDataMoved);
        var after = await ReadOwnerAsync();
        after.PasswordHash.ShouldBe(before.PasswordHash);
        after.CredentialVersion.ShouldBe(before.CredentialVersion + 1);
        (await _owner.GetAsync(DevicesPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task MoveCredentialVersionAsync(AuditusDbContext context)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.OwnerAccounts.ExecuteUpdateAsync(
            setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1));
        await transaction.CommitAsync();
    }

    private Task<HttpResponseMessage> RaceAsync(Func<Task<HttpResponseMessage>> request) =>
        SignOutEverywhereRace.RunAsync(_time.GetUtcNow().UtcDateTime, request);

    private async Task<string> StartEnrolmentAsync()
    {
        var response = await _owner.PostAsync(EnrolmentPath, null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("secret").GetString()!;
    }

    private string CodeAt(string base32Secret)
    {
        Base32.TryDecode(base32Secret, out var secret).ShouldBeTrue();
        return Totp.Code(secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));
    }

    private static async Task<OwnerAccount> ReadOwnerAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerAccounts.AsNoTracking().SingleAsync();
    }
}
