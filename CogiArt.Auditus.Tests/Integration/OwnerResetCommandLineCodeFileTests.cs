// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Presentation.Hosting;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The command <c>--reset-owner</c> and the setup code file: <c>--confirm</c> deletes the file, so the next start makes a new code;
/// without <c>--confirm</c> the file stays; a file that cannot be deleted stops the reset before the database is touched. A marker file
/// beside an empty mark stops it too, and taking the sign-in back clears that.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OwnerResetCommandLineCodeFileTests
{
    private const string SetupCodePathKey = "Auditus:Deployment:SetupCodePath";
    private const string KeptCode = "ABCD-EFGH-JKMN-PQRS";

    private string _folder = null!;
    private string _codeFile = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Directory.CreateTempSubdirectory("auditus-reset-cli-").FullName;
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
        File.WriteAllText(_codeFile, KeptCode);
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task The_confirmed_reset_deletes_the_setup_code_file()
    {
        var exit = await OwnerResetCommandLine.RunAsync(Args(OwnerResetCommandLine.ConfirmSwitch));

        exit.ShouldBe(OwnerResetCommandLine.SucceededExitCode);
        File.Exists(_codeFile).ShouldBeFalse();
    }

    [Test]
    public async Task The_reset_without_confirmation_keeps_the_setup_code_file()
    {
        var exit = await OwnerResetCommandLine.RunAsync(Args());

        exit.ShouldBe(OwnerResetCommandLine.SucceededExitCode);
        File.ReadAllText(_codeFile).ShouldBe(KeptCode);
    }

    [Test]
    public async Task A_code_file_that_cannot_be_deleted_stops_the_reset_before_the_database()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Ignore("An open file blocks its deletion only on Windows.");
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await context.SignInEvents.CountAsync()).ShouldBe(0);
        }

        int exit;
        using (new FileStream(_codeFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            exit = await OwnerResetCommandLine.RunAsync(Args(OwnerResetCommandLine.ConfirmSwitch));
        }

        exit.ShouldBe(OwnerResetCommandLine.FailedExitCode);
        File.Exists(_codeFile).ShouldBeTrue();
        await using var after = TestDatabase.CreateContext();
        (await after.SignInEvents.CountAsync()).ShouldBe(0);
    }

    [TestCase("no number")]
    [TestCase("")]
    [TestCase("0b6f4c1e-5d2a-4f37-9a8b-c3d4e5f60718\n")]
    public async Task With_a_marker_file_and_an_empty_mark_nothing_is_reset(string text)
    {
        await SeedOwnerAsync();
        var marker = Path.Combine(_folder, "marker");
        await File.WriteAllTextAsync(marker, text);

        (await OwnerResetCommandLine.RunAsync(Args(), marker)).ShouldBe(OwnerResetCommandLine.SucceededExitCode);
        (await OwnerResetCommandLine.RunAsync(Args(OwnerResetCommandLine.ConfirmSwitch), marker)).ShouldBe(OwnerResetCommandLine.FailedExitCode);

        OwnerResetCommandLine.MarkerNotice.ShouldContain("auditus-owner --move-back --confirm");
        File.ReadAllText(_codeFile).ShouldBe(KeptCode);
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(1);
        (await context.SignInEvents.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Taking_the_sign_in_back_clears_the_marker_file_that_stops_the_reset()
    {
        await SeedOwnerAsync();
        var marker = Path.Combine(_folder, "marker");
        await File.WriteAllTextAsync(marker, $"{Guid.NewGuid()}\n");
        (await OwnerResetCommandLine.RunAsync(Args(OwnerResetCommandLine.ConfirmSwitch), marker)).ShouldBe(OwnerResetCommandLine.FailedExitCode);

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerMove(context).TakeBackAsync(
                MoveMarkerReader.Read(marker), () => true, DateTime.UtcNow, CancellationToken.None)).ShouldBe(OwnerMoveBack.Done);
        }

        File.Delete(marker);
        (await OwnerResetCommandLine.RunAsync(Args(OwnerResetCommandLine.ConfirmSwitch), marker)).ShouldBe(OwnerResetCommandLine.SucceededExitCode);
    }

    private static async Task SeedOwnerAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "reset-cli-hash", CreatedUtc = DateTime.UtcNow, PasswordChangedUtc = DateTime.UtcNow,
        });
        await context.SaveChangesAsync();
    }

    private string[] Args(params string[] switches) =>
    [
        OwnerResetCommandLine.ResetSwitch,
        .. switches,
        TestDatabase.ConnectionArgument,
        $"--{SetupCodePathKey}={_codeFile}",
    ];
}
