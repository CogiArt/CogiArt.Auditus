// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The command <c>--after-restore</c>: what a run ends and keeps, that the run without confirmation changes nothing, also on a database
/// older than the program, and that the confirmed run migrates first and refuses a database newer than the program.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AfterRestoreTests
{
    private const string MigrationBeforeCredentialVersion = "20261224020553_SpeechPause";
    private const string UnknownMigration = "29990101000000_FromALaterRelease";

    private static readonly DateTime Now = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync();
            await context.Database.ExecuteSqlAsync($"DELETE FROM \"__EFMigrationsHistory\" WHERE migration_id = {UnknownMigration}");
        }

        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public async Task The_run_ends_every_access_and_raises_the_version()
    {
        await SeedAsync();
        var version = await ActingSession.VersionAsync();

        AfterRestoreAccess ended;
        await using (var context = TestDatabase.CreateContext())
        {
            ended = await new AfterRestoreCleanup(context).EndAsync(Now, CancellationToken.None);
        }

        ended.ShouldBe(new AfterRestoreAccess(1, 1, 1, 1, 1, 1, 1, 1));
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync(session => session.RevokedUtc == null)).ShouldBe(0);
        (await check.Set<McpAccessToken>().CountAsync(token => token.RevokedUtc == null)).ShouldBe(0);
        (await check.Set<AppLinkClient>().Select(link => link.State).ToListAsync()).ShouldBe([AppLinkClientState.Revoked]);
        (await check.VaultDevices.CountAsync(device => device.RevokedUtc == null)).ShouldBe(0);
        (await check.ChannelVaults.Select(vault => vault.PairingCodeHash).SingleAsync()).ShouldBeNull();
        (await check.PendingSecurityChanges.CountAsync()).ShouldBe(0);
        (await check.OwnerPasskeys.Select(passkey => passkey.Label).ToListAsync()).ShouldBe(["finished"]);
        (await check.OwnerRecoveryCodes.CountAsync()).ShouldBe(1);
        (await ActingSession.VersionAsync()).ShouldBe(version + 1);
    }

    [Test]
    public async Task Nothing_of_the_shared_sign_in_from_the_backup_holds_again()
    {
        await SeedAsync();
        await EmergencyLinkSeed.SeedAsync(Now.AddMinutes(-1));
        await using (var context = TestDatabase.CreateContext())
        {
            await HouseSignInRows.SeedAsync((await context.OwnerSessions.AsNoTracking().SingleAsync()).Id, Now);
            await context.Set<AppLinkSource>().ExecuteUpdateAsync(
                setters => setters.SetProperty(source => source.SameServerLinkId, source => source.LinkId));

            await new AfterRestoreCleanup(context).EndAsync(Now, CancellationToken.None);
        }

        await EmergencyLinkSeed.ShouldAllBeEndedAsync(Now);
        await using var check = TestDatabase.CreateContext();
        (await check.Set<SignInDerivedSession>().CountAsync()).ShouldBe(0);
        (await check.Set<SignInPendingSignOff>().CountAsync()).ShouldBe(0);
        var connection = await check.Set<AppLinkSource>().AsNoTracking().SingleAsync();
        connection.State.ShouldBe(AppLinkLinkState.Active);
        connection.SameServerLinkId.ShouldBeNull();
    }

    [Test]
    public async Task A_passkey_that_waited_when_the_backup_was_made_is_removed_after_its_wait_is_over()
    {
        await SeedAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            await new AfterRestoreCleanup(context).EndAsync(Now.AddDays(30), CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerPasskeys.Select(passkey => passkey.Label).ToListAsync()).ShouldBe(["finished"]);
    }

    [Test]
    public async Task The_run_without_confirmation_changes_nothing()
    {
        await SeedAsync();
        var version = await ActingSession.VersionAsync();
        var output = new StringWriter();

        var exit = await AfterRestoreCommandLine.ListAsync(
            [AfterRestoreCommandLine.AfterRestoreSwitch, TestDatabase.ConnectionArgument], output, TextWriter.Null);

        exit.ShouldBe(AfterRestoreCommandLine.SucceededExitCode);
        output.ToString().ShouldContain("tokens of AI tools: 1");
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync(session => session.RevokedUtc == null)).ShouldBe(1);
        (await check.Set<McpAccessToken>().CountAsync(token => token.RevokedUtc == null)).ShouldBe(1);
        (await ActingSession.VersionAsync()).ShouldBe(version);
    }

    [Test]
    public async Task The_run_without_confirmation_reads_a_database_older_than_the_program()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeCredentialVersion);
        }

        var output = new StringWriter();

        var exit = await AfterRestoreCommandLine.ListAsync(
            [AfterRestoreCommandLine.AfterRestoreSwitch, TestDatabase.ConnectionArgument], output, TextWriter.Null);

        exit.ShouldBe(AfterRestoreCommandLine.SucceededExitCode);
        output.ToString().ShouldContain("migrations pending");
    }

    [Test]
    public async Task The_confirmed_run_migrates_first()
    {
        await using var factory = new AuditusApiFactory();
        var services = factory.Services;
        await using (var context = TestDatabase.CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeCredentialVersion);
        }

        var output = new StringWriter();

        var exit = await AfterRestoreCommandLine.ConfirmAsync(services, output, TextWriter.Null);

        exit.ShouldBe(AfterRestoreCommandLine.SucceededExitCode);
        output.ToString().TrimEnd().Split(Environment.NewLine)[^1].ShouldBe(AfterRestoreCommandLine.DoneLine);
        await using var check = TestDatabase.CreateContext();
        (await check.Database.GetPendingMigrationsAsync()).ShouldBeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_no_and_switched_off_tools_from_after_the_backup_hold_after_the_restore(bool backupHasBoth)
    {
        await using var factory = new AuditusApiFactory();
        var services = factory.Services;
        await SeedAsync();
        if (backupHasBoth)
        {
            await using var backup = TestDatabase.CreateContext();
            await new McpSettingsRepository(backup).SetEnabledAsync(true, Now, CancellationToken.None);
            backup.Set<McpAccessToken>().Add(new McpAccessToken
            {
                Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, IssuedFor = McpDefaults.RatioApp, Label = McpDefaults.RatioLabel,
                TokenHash = new string('f', 64), DisplaySuffix = "rati", CreatedUtc = Now, ExpiresUtc = Now.AddYears(9),
            });
            await backup.SaveChangesAsync();
        }

        var exit = await AfterRestoreCommandLine.ConfirmAsync(services, TextWriter.Null, TextWriter.Null);

        exit.ShouldBe(AfterRestoreCommandLine.SucceededExitCode);
        await using var check = TestDatabase.CreateContext();
        (await check.McpSettings.Select(setting => setting.Enabled).ToListAsync()).ShouldBe([false]);
        (await check.Set<McpAccessToken>().SingleAsync(token => token.IssuedFor == McpDefaults.RatioApp)).RevokedUtc.ShouldNotBeNull();
        (await check.Set<McpAccessToken>().CountAsync(token => token.RevokedUtc == null)).ShouldBe(0);
    }

    [Test]
    public async Task The_confirmed_run_refuses_a_database_newer_than_the_program_and_changes_nothing()
    {
        await using var factory = new AuditusApiFactory();
        var services = factory.Services;
        await SeedAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO \"__EFMigrationsHistory\" (migration_id, product_version) VALUES ({UnknownMigration}, '10.0.0')");
        }

        var output = new StringWriter();

        var exit = await AfterRestoreCommandLine.ConfirmAsync(services, output, TextWriter.Null);

        exit.ShouldBe(AfterRestoreCommandLine.FailedExitCode);
        output.ToString().ShouldNotContain(AfterRestoreCommandLine.DoneLine);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync(session => session.RevokedUtc == null)).ShouldBe(1);
    }

    [TestCase(new[] { "--after-restore" }, true, false)]
    [TestCase(new[] { "--after-restore", "--confirm" }, true, true)]
    [TestCase(new[] { "--after-restore", "--environment", "Production", "--confirm" }, true, false)]
    [TestCase(new[] { "--After-Restore", "--confirm" }, false, false)]
    [TestCase(new[] { "--confirm" }, false, false)]
    [TestCase(new string[0], false, false)]
    public void The_command_runs_only_with_the_switch_first(string[] args, bool requested, bool confirmed)
    {
        AfterRestoreCommandLine.IsRequested(args).ShouldBe(requested);
        AfterRestoreCommandLine.IsConfirmed(args).ShouldBe(confirmed);
    }

    [Test]
    public void The_switches_never_reach_the_configuration()
    {
        AfterRestoreCommandLine.ConfigurationArguments(["--after-restore", "--confirm", "--environment", "Production"])
            .ShouldBe(["--environment", "Production"]);
    }

    private static async Task SeedAsync()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.OwnerAccounts.Add(new OwnerAccount
            {
                Id = SingleRowIds.OwnerAccount, PasswordHash = "stored-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
            });
            context.SignInEvents.Add(new SignInEvent
            {
                Id = Guid.NewGuid(), OccurredUtc = Now, Kind = SignInEventKind.SignIn, Outcome = SignInEventOutcome.Succeeded,
                DevicePlatform = DevicePlatform.Windows, DeviceBrowser = DeviceBrowser.Edge,
            });
            context.OwnerPasskeys.Add(NewPasskey("finished", 1, null));
            context.OwnerPasskeys.Add(NewPasskey("waiting", 2, Now.AddHours(RecoveryRestrictionDefaults.WaitHours)));
            context.OwnerRecoveryCodes.Add(new OwnerRecoveryCode
            {
                Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CodeHash = "recovery-code", CreatedUtc = Now,
            });
            context.Set<McpAccessToken>().Add(new McpAccessToken
            {
                Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, Label = "restore test", TokenHash = new string('a', 64),
                DisplaySuffix = "abcd", CreatedUtc = Now, ExpiresUtc = Now.AddDays(30),
            });
            context.Set<AppLinkClient>().AddRange(
                new AppLinkClient
                {
                    Id = Guid.NewGuid(), Label = "active", State = AppLinkClientState.Active, TokenHash = new string('b', 64),
                    ProtectedLinkKey = "protected-link-key", AllowedSections = "ai-providers", CreatedUtc = Now,
                },
                new AppLinkClient
                {
                    Id = Guid.NewGuid(), Label = "waiting", State = AppLinkClientState.Waiting, CodeHash = new string('c', 64),
                    ProtectedCodeSecret = "protected-code-secret", CodeExpiresUtc = Now.AddMinutes(10), AllowedSections = "ai-providers",
                    CreatedUtc = Now,
                });
            context.VaultDevices.Add(new VaultDevice
            {
                Id = Guid.NewGuid(), Name = "restore test", TokenHash = new string('d', 64), Origin = "chrome-extension://" + new string('a', 32),
                CreatedUtc = Now,
            });
            await context.SaveChangesAsync();
        }

        var session = await ActingSession.SeedAsync(Now);
        await using var repositories = TestDatabase.CreateContext();
        await new ChannelVaultRepository(repositories).SetPairingCodeAsync(new string('e', 64), Now.AddMinutes(10), Now, CancellationToken.None);
        await new PendingSecurityChangeRepository(repositories)
            .AnnounceAsync(SignInEventKind.PasswordChange, Guid.Empty, session, Now, CancellationToken.None);
    }

    private static OwnerPasskey NewPasskey(string label, byte credential, DateTime? untrustedUntilUtc) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = SingleRowIds.OwnerAccount,
        CredentialId = [credential],
        PublicKey = [credential],
        Label = label,
        CreatedUtc = Now,
        UntrustedUntilUtc = untrustedUntilUtc,
    };
}
