// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Api;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The reset from the server's command line against the guarded test database: it removes the owner with its sessions and passkeys, lifts every lock
/// and writes one <c>SignInReset</c> row, like <c>reset-password.ps1</c>; without an owner it still lifts the locks; the check alone
/// changes nothing. The switch runs only as the first argument, the confirmation is a second switch, and neither reaches the
/// configuration.
/// </summary>
[TestFixture]
public class OwnerResetTests
{
    private const string UnknownMark = "a value of a later version";

    private static readonly DateTime Now = new(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task The_reset_removes_the_owner_and_its_sessions_lifts_every_lock_and_logs_one_row()
    {
        await SeedOwnerWithSessionAndLockAsync();
        await using var context = TestDatabase.CreateContext();
        var reset = new OwnerReset(context);
        (await reset.OwnerExistsAsync(CancellationToken.None)).ShouldBeTrue();

        (await reset.ResetAsync(Now, false, CancellationToken.None)).ShouldBe(OwnerResetOutcome.Removed);

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(0);
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(0);
        (await check.AuthThrottles.CountAsync()).ShouldBe(0);
        var logged = await check.SignInEvents.SingleAsync();
        logged.Kind.ShouldBe(SignInEventKind.SignInReset);
        logged.Outcome.ShouldBe(SignInEventOutcome.Succeeded);
        logged.OccurredUtc.ShouldBe(Now);
        logged.Ip.ShouldBeNull();
    }

    [Test]
    public async Task A_session_from_another_app_ends_with_the_owner_and_that_app_is_still_told()
    {
        await SeedOwnerWithSessionAndLockAsync();
        await using var context = TestDatabase.CreateContext();
        await HouseSignInRows.SeedAsync((await context.OwnerSessions.AsNoTracking().SingleAsync()).Id, Now);
        var row = await context.Set<SignInDerivedSession>().AsNoTracking().SingleAsync();

        await new OwnerReset(context).ResetAsync(Now, false, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
        (await check.Set<SignInDerivedSession>().CountAsync()).ShouldBe(0);
        var signOff = await check.Set<SignInPendingSignOff>().AsNoTracking().SingleAsync();
        (signOff.LinkId, signOff.AttemptId, signOff.Kind, signOff.ProtectedReference, signOff.CreatedUtc)
            .ShouldBe((row.LinkId, row.AttemptId, row.Kind, row.ProtectedReference, Now));
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task The_reset_ends_the_emergency_links_and_keeps_the_connection_to_the_other_app(string? mark)
    {
        await SeedOwnerWithSessionAndLockAsync();
        if (mark is not null)
        {
            await MarkAsync(mark);
        }

        await EmergencyLinkSeed.SeedAsync(Now.AddMinutes(-1));
        await using var context = TestDatabase.CreateContext();
        await HouseSignInRows.SeedAsync((await context.OwnerSessions.AsNoTracking().SingleAsync()).Id, Now);
        var connection = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();

        await new OwnerReset(context).ResetAsync(Now, false, CancellationToken.None);

        await EmergencyLinkSeed.ShouldAllBeEndedAsync(Now);
        await using var check = TestDatabase.CreateContext();
        var kept = await check.Set<AppLinkSource>().AsNoTracking().SingleAsync();
        (kept.LinkId, kept.State, kept.SourceAddress, kept.ProtectedToken, kept.ProtectedLinkKey).ShouldBe(
            (connection.LinkId, AppLinkLinkState.Active, connection.SourceAddress, connection.ProtectedToken, connection.ProtectedLinkKey));
    }

    [Test]
    public async Task Without_an_owner_the_reset_still_lifts_every_lock()
    {
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.AuthThrottles.Add(new AuthThrottleEntry { Key = "pw:global", Failures = 3, WindowStartUtc = Now });
            await seed.SaveChangesAsync();
        }

        await using var context = TestDatabase.CreateContext();
        (await new OwnerReset(context).ResetAsync(Now, false, CancellationToken.None)).ShouldBe(OwnerResetOutcome.NoOwner);

        await using var check = TestDatabase.CreateContext();
        (await check.AuthThrottles.CountAsync()).ShouldBe(0);
        (await check.SignInEvents.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_check_alone_changes_nothing()
    {
        await SeedOwnerWithSessionAndLockAsync();
        await using var context = TestDatabase.CreateContext();

        (await new OwnerReset(context).OwnerExistsAsync(CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(1);
        (await check.AuthThrottles.CountAsync()).ShouldBe(1);
        (await check.SignInEvents.CountAsync()).ShouldBe(0);
    }

    [TestCase(new[] { "--reset-owner" }, true, false)]
    [TestCase(new[] { "--reset-owner", "--confirm" }, true, true)]
    [TestCase(new[] { "--urls", "http://127.0.0.1:5080", "--reset-owner" }, false, false)]
    [TestCase(new[] { "--Reset-Owner", "--confirm" }, false, true)]
    [TestCase(new[] { "--reset-owner", "--environment", "Production", "--confirm" }, true, false)]
    [TestCase(new[] { "--confirm" }, false, false)]
    [TestCase(new string[0], false, false)]
    public void The_reset_runs_only_with_the_switch_first(string[] args, bool requested, bool confirmed)
    {
        OwnerResetCommandLine.IsRequested(args).ShouldBe(requested);
        OwnerResetCommandLine.IsConfirmed(args).ShouldBe(confirmed);
    }

    [Test]
    public void The_switches_never_reach_the_configuration()
    {
        OwnerResetCommandLine.ConfigurationArguments(["--reset-owner", "--confirm", "--environment", "Production"])
            .ShouldBe(["--environment", "Production"]);
        OwnerResetCommandLine.ConfigurationArguments(["--reset-owner", "--confirm", "--clear-recipient", "--environment", "Production"])
            .ShouldBe(["--environment", "Production"]);
    }

    [TestCase(new[] { "--reset-owner", "--confirm", "--clear-recipient" }, true)]
    [TestCase(new[] { "--reset-owner", "--clear-recipient" }, false)]
    [TestCase(new[] { "--reset-owner", "--confirm", "--environment", "--clear-recipient" }, false)]
    [TestCase(new[] { "--reset-owner", "--confirm" }, false)]
    public void The_recipient_is_removed_only_with_its_switch_right_after_the_confirmation(string[] args, bool clear)
    {
        OwnerResetCommandLine.IsClearRecipient(args).ShouldBe(clear);
    }

    [Test]
    public async Task On_request_the_reset_removes_the_notification_recipient_and_otherwise_keeps_it()
    {
        await SeedOwnerWithSessionAndLockAsync();
        await SeedRecipientAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerReset(context).ResetAsync(Now, false, CancellationToken.None);
        }

        await using (var kept = TestDatabase.CreateContext())
        {
            (await kept.OwnerNotificationSettings.SingleAsync()).ChatId.ShouldNotBeNull();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerReset(context).ResetAsync(Now, true, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var setting = await check.OwnerNotificationSettings.SingleAsync();
        (setting.ProtectedBotToken, setting.BotUserName, setting.ChatId, setting.PairedUtc, setting.ChannelState)
            .ShouldBe(((string?)null, (string?)null, (long?)null, (DateTime?)null, OwnerNotificationChannelState.NotConfigured));
    }

    [Test]
    public async Task The_reset_disconnects_every_connected_app_and_drops_a_waiting_code()
    {
        await SeedOwnerWithSessionAndLockAsync();
        var earlier = Now.AddDays(-3);
        await SeedAppLinksAsync(
            Link("active", AppLinkClientState.Active, tokenHash: new string('a', 64)),
            Link("waiting", AppLinkClientState.Waiting, codeHash: new string('b', 64)),
            Link("revoked", AppLinkClientState.Revoked, tokenHash: new string('c', 64), revokedUtc: earlier));

        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerReset(context).ResetAsync(Now, false, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var links = await check.Set<AppLinkClient>().AsNoTracking().OrderBy(link => link.Label).ToListAsync();
        links.Select(link => (link.Label, link.State, link.RevokedUtc)).ShouldBe(
        [
            ("active", AppLinkClientState.Revoked, (DateTime?)Now),
            ("revoked", AppLinkClientState.Revoked, (DateTime?)earlier),
        ]);
        links[0].TokenHash.ShouldNotBeNull();
        links[0].ProtectedLinkKey.ShouldNotBeNull();
    }

    [TestCase("move-running")]
    [TestCase(UnknownMark)]
    public async Task A_marked_owner_is_not_reset_and_nothing_changes(string mark)
    {
        await SeedOwnerWithSessionAndLockAsync();
        await SeedRecipientAsync();
        await SeedAppLinksAsync(Link("waiting", AppLinkClientState.Waiting, codeHash: new string('b', 64)));
        await MarkAsync(mark);
        await using var context = TestDatabase.CreateContext();
        var reset = new OwnerReset(context);
        (await reset.IsRefusedAsync(CancellationToken.None)).ShouldBeTrue();

        (await reset.ResetAsync(Now, true, CancellationToken.None)).ShouldBe(OwnerResetOutcome.Refused);

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(1);
        (await check.OwnerSessions.CountAsync()).ShouldBe(1);
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(1);
        (await check.AuthThrottles.CountAsync()).ShouldBe(1);
        (await check.SignInEvents.CountAsync()).ShouldBe(0);
        (await check.OwnerNotificationSettings.SingleAsync()).ChatId.ShouldNotBeNull();
        (await check.Set<AppLinkClient>().CountAsync()).ShouldBe(1);
    }

    [TestCase(true, OwnerResetCommandLine.FailedExitCode)]
    [TestCase(false, OwnerResetCommandLine.SucceededExitCode)]
    public async Task The_command_line_leaves_a_marked_owner_and_the_setup_code_file(bool confirmed, int exitCode)
    {
        await SeedOwnerWithSessionAndLockAsync();
        await MarkAsync(UnknownMark);
        var codeFile = Path.Combine(Path.GetTempPath(), $"auditus-reset-code-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(codeFile, "code");
        try
        {
            List<string> args = [OwnerResetCommandLine.ResetSwitch];
            if (confirmed)
            {
                args.Add(OwnerResetCommandLine.ConfirmSwitch);
            }

            args.Add(TestDatabase.ConnectionArgument);
            args.Add($"--Auditus:Deployment:SetupCodePath={codeFile}");

            var (exit, printed) = await RunPrintingAsync([.. args]);

            exit.ShouldBe(exitCode);
            printed.ShouldNotContain(OwnerResetCommandLine.DoneLine);
            File.Exists(codeFile).ShouldBeTrue();
            await using var check = TestDatabase.CreateContext();
            (await check.OwnerAccounts.CountAsync()).ShouldBe(1);
        }
        finally
        {
            File.Delete(codeFile);
        }
    }

    [Test]
    public async Task With_the_sign_in_at_the_house_every_access_ends_and_the_owner_row_stays_closed()
    {
        await SeedOwnerWithSessionAndLockAsync();
        await SeedPendingChangeAndTokenAsync();
        await SeedAppLinksAsync(
            Link("waiting", AppLinkClientState.Waiting, codeHash: new string('b', 64)),
            Link("connected", AppLinkClientState.Active, tokenHash: new string('a', 64)));
        await MarkAsync(OwnDoorMarks.AtHouse);
        await using (var issuing = TestDatabase.CreateContext())
        {
            issuing.Set<McpAccessToken>().Add(new McpAccessToken
            {
                Id = Guid.NewGuid(),
                OwnerId = SingleRowIds.OwnerAccount,
                IssuedFor = McpDefaults.RatioApp,
                Label = McpDefaults.RatioLabel,
                TokenHash = new string('d', 64),
                DisplaySuffix = "rati",
                Scope = McpScopes.Masked,
                CreatedUtc = Now,
                ExpiresUtc = Now.AddDays(30),
            });
            await issuing.SaveChangesAsync();
        }

        string hash;
        long version;
        await using (var before = TestDatabase.CreateContext())
        {
            var owner = await before.OwnerAccounts.SingleAsync();
            (hash, version) = (owner.PasswordHash, owner.CredentialVersion);
        }

        await using var context = TestDatabase.CreateContext();
        var reset = new OwnerReset(context);
        (await reset.IsRefusedAsync(CancellationToken.None)).ShouldBeFalse();

        (await reset.ResetAsync(Now, false, CancellationToken.None)).ShouldBe(OwnerResetOutcome.AccessEnded);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.OwnerAccounts.SingleAsync();
        stored.PasswordHash.ShouldBe(hash);
        stored.OwnDoorMark.ShouldBe(OwnDoorMarks.AtHouse);
        OwnDoor.IsOpen(stored).ShouldBeFalse();
        stored.CredentialVersion.ShouldBe(version + 1);
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(0);
        (await check.PendingSecurityChanges.CountAsync()).ShouldBe(0);
        var ended = await check.Set<McpAccessToken>().SingleAsync();
        (ended.IssuedFor, ended.RevokedUtc).ShouldBe((McpDefaults.RatioApp, Now));
        (await check.AuthThrottles.CountAsync()).ShouldBe(0);
        (await check.SignInEvents.CountAsync()).ShouldBe(1);
        var link = await check.Set<AppLinkClient>().SingleAsync();
        link.State.ShouldBe(AppLinkClientState.Revoked);
    }

    [Test]
    public async Task A_confirmed_reset_with_the_sign_in_at_the_house_succeeds_and_says_where_the_password_is_reset()
    {
        await SeedOwnerWithSessionAndLockAsync();
        await MarkAsync(OwnDoorMarks.AtHouse);
        var codeFile = Path.Combine(Path.GetTempPath(), $"auditus-reset-code-{Guid.NewGuid():N}.txt");

        var (exit, printed) = await RunPrintingAsync(
            OwnerResetCommandLine.ResetSwitch,
            OwnerResetCommandLine.ConfirmSwitch,
            TestDatabase.ConnectionArgument,
            $"--Auditus:Deployment:SetupCodePath={codeFile}");

        exit.ShouldBe(OwnerResetCommandLine.SucceededExitCode);
        printed.ShouldContain(OwnerResetCommandLine.AccessEndedNotice);
        printed.TrimEnd().Split('\n')[^1].Trim().ShouldBe(OwnerResetCommandLine.DoneLine);
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task The_reset_ends_the_paired_browser_extensions_and_a_waiting_pairing_code(string? mark)
    {
        await SeedOwnerWithSessionAndLockAsync();
        if (mark is not null)
        {
            await MarkAsync(mark);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            context.VaultDevices.Add(new VaultDevice
            {
                Id = Guid.NewGuid(), Name = "laptop", TokenHash = new string('d', 64),
                Origin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop", CreatedUtc = Now,
            });
            await context.SaveChangesAsync();
            await new ChannelVaultRepository(context).SetPairingCodeAsync(
                new string('e', 64), Now.AddMinutes(5), Now, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new OwnerReset(context).ResetAsync(Now, false, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.VaultDevices.SingleAsync()).RevokedUtc.ShouldNotBeNull();
        var vault = await check.ChannelVaults.SingleAsync();
        vault.PairingCodeHash.ShouldBeNull();
        vault.PairingCodeExpiresUtc.ShouldBeNull();
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task The_output_of_a_confirmed_reset_names_the_browser_extensions(string? mark)
    {
        await SeedOwnerWithSessionAndLockAsync();
        if (mark is not null)
        {
            await MarkAsync(mark);
        }

        var codeFile = Path.Combine(Path.GetTempPath(), $"auditus-reset-code-{Guid.NewGuid():N}.txt");
        var (exit, printed) = await RunPrintingAsync(
            OwnerResetCommandLine.ResetSwitch,
            OwnerResetCommandLine.ConfirmSwitch,
            TestDatabase.ConnectionArgument,
            $"--Auditus:Deployment:SetupCodePath={codeFile}");

        exit.ShouldBe(OwnerResetCommandLine.SucceededExitCode);
        printed.ShouldContain("browser extension");
    }

    private static async Task SeedPendingChangeAndTokenAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.PendingSecurityChanges.Add(new PendingSecurityChange
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Kind = SignInEventKind.PasswordChange,
            RequestedUtc = Now,
            EffectiveUtc = Now.AddHours(48),
        });
        context.Set<McpAccessToken>().Add(new McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Label = "reset-test-token",
            TokenHash = new string('c', 64),
            DisplaySuffix = "wxyz",
            Scope = McpScopes.Masked,
            CreatedUtc = Now,
            ExpiresUtc = Now.AddDays(30),
        });
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task A_confirmed_reset_ends_with_the_done_line()
    {
        await SeedOwnerWithSessionAndLockAsync();
        var codeFile = Path.Combine(Path.GetTempPath(), $"auditus-reset-code-{Guid.NewGuid():N}.txt");

        var (exit, printed) = await RunPrintingAsync(
            OwnerResetCommandLine.ResetSwitch,
            OwnerResetCommandLine.ConfirmSwitch,
            TestDatabase.ConnectionArgument,
            $"--Auditus:Deployment:SetupCodePath={codeFile}");

        exit.ShouldBe(OwnerResetCommandLine.SucceededExitCode);
        printed.TrimEnd().Split('\n')[^1].Trim().ShouldBe(OwnerResetCommandLine.DoneLine);
    }

    private static async Task<(int Exit, string Printed)> RunPrintingAsync(params string[] args)
    {
        var original = Console.Out;
        using var printed = new StringWriter();
        Console.SetOut(printed);
        try
        {
            return (await OwnerResetCommandLine.RunAsync(args), printed.ToString());
        }
        finally
        {
            Console.SetOut(original);
        }
    }

    private static async Task MarkAsync(string mark)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlAsync($"UPDATE owner_account SET own_door_mark = {mark}, move_number = {Guid.NewGuid()}");
    }

    private static AppLinkClient Link(
        string label, AppLinkClientState state, string? tokenHash = null, string? codeHash = null, DateTime? revokedUtc = null) => new()
    {
        Id = Guid.NewGuid(),
        Label = label,
        State = state,
        TokenHash = tokenHash,
        ProtectedLinkKey = tokenHash is null ? null : "protected-link-key",
        CodeHash = codeHash,
        ProtectedCodeSecret = codeHash is null ? null : "protected-code-secret",
        CodeExpiresUtc = codeHash is null ? null : Now.AddMinutes(10),
        AllowedSections = "ai-providers",
        CreatedUtc = Now.AddDays(-5),
        RevokedUtc = revokedUtc,
    };

    private static async Task SeedAppLinksAsync(params AppLinkClient[] links)
    {
        await using var context = TestDatabase.CreateContext();
        context.Set<AppLinkClient>().AddRange(links);
        await context.SaveChangesAsync();
    }

    private static async Task SeedRecipientAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerNotificationSettings.Add(new OwnerNotificationSetting
        {
            Id = SingleRowIds.OwnerNotificationSetting,
            TelegramEnabled = true,
            ProtectedBotToken = "protected-bot-token",
            BotUserName = "stranger_bot",
            ChatId = 4711,
            PairedUtc = Now,
            ChannelState = OwnerNotificationChannelState.Ready,
            UpdatedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    private static async Task SeedOwnerWithSessionAndLockAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = new AspNetOwnerPasswordHasher().Hash("reset-test-password-1"),
            CreatedUtc = Now,
            PasswordChangedUtc = Now,
        });
        context.OwnerSessions.Add(new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = OwnerSessionTokens.New().Hash,
            AuthMethod = OwnerAuthMethod.Password,
            CreatedUtc = Now.AddMinutes(-1),
            LastSeenUtc = Now.AddMinutes(-1),
            AuthenticatedUtc = Now.AddMinutes(-1),
            IdleExpiresUtc = Now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = Now.AddDays(OwnerSessionDefaults.AbsoluteDays),
        });
        context.OwnerPasskeys.Add(new OwnerPasskey
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            CredentialId = [1, 2, 3],
            PublicKey = [4, 5, 6],
            Label = "reset-test-passkey",
            CreatedUtc = Now,
        });
        context.AuthThrottles.Add(new AuthThrottleEntry { Key = "pw:ip:203.0.113.9", Failures = 5, WindowStartUtc = Now, LockedUntilUtc = Now.AddMinutes(15) });
        await context.SaveChangesAsync();
    }
}
