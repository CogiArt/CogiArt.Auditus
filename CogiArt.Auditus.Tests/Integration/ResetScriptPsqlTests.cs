// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The statements of <c>scripts/reset-password.ps1</c> run by psql itself in one <c>-c</c> call, as the script runs them. psql is
/// found through <c>PGBIN</c>, the <c>PATH</c> or the usual installation folders; without it the test is skipped on a developer
/// computer and fails where the variable <c>CI</c> is set.
/// </summary>
[TestFixture]
public class ResetScriptPsqlTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TestCase(null, true, 0)]
    [TestCase(OwnDoorMarks.AtHouse, true, 1)]
    [TestCase(OwnDoorMarks.MoveRunning, false, 1)]
    public async Task The_statements_run_through_psql(string? mark, bool runs, int ownersLeft)
    {
        var psql = FindPsql();
        if (psql is null)
        {
            Environment.GetEnvironmentVariable("CI").ShouldBeNullOrEmpty("psql is missing on the build server");
            Assert.Ignore("psql is not installed on this computer.");
        }

        await SeedAsync(mark);

        var exitCode = await RunAsync(psql!, ResetScript.DeleteSql());

        (exitCode == 0).ShouldBe(runs);
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(ownersLeft);
        (await context.VaultDevices.CountAsync(device => device.RevokedUtc == null)).ShouldBe(runs ? 0 : 1);
        (await context.ChannelVaults.CountAsync(vault => vault.PairingCodeHash != null)).ShouldBe(runs ? 0 : 1);
    }

    private static async Task SeedAsync(string? mark)
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "stored-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
            OwnDoorMark = mark,
        });
        context.VaultDevices.Add(new VaultDevice
        {
            Id = Guid.NewGuid(), Name = "psql test", TokenHash = new string('a', 64), Origin = "chrome-extension://" + new string('a', 32),
            CreatedUtc = Now,
        });
        await context.SaveChangesAsync();
        await new ChannelVaultRepository(context).SetPairingCodeAsync(new string('b', 64), Now.AddMinutes(10), Now, CancellationToken.None);
    }

    private static async Task<int> RunAsync(string psql, string sql)
    {
        var connection = new NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString);
        var start = new ProcessStartInfo(psql) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[]
                 {
                     "-h", connection.Host!, "-p", $"{connection.Port}", "-U", connection.Username!, "-d", connection.Database!,
                     "-w", "-v", "ON_ERROR_STOP=1", "-tAq", "-c", sql,
                 })
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["PGPASSWORD"] = connection.Password;
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        await TestContext.Out.WriteLineAsync(await output + await error);
        return process.ExitCode;
    }

    private static string? FindPsql()
    {
        var name = OperatingSystem.IsWindows() ? "psql.exe" : "psql";
        var folders = new[] { Environment.GetEnvironmentVariable("PGBIN") }
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
            .Concat(VersionFolders(@"C:\PostgreSQL"))
            .Concat(VersionFolders(@"C:\Program Files\PostgreSQL"))
            .Concat(VersionFolders("/usr/lib/postgresql"));
        return folders.Where(folder => !string.IsNullOrWhiteSpace(folder))
            .Select(folder => Path.Combine(folder!, name))
            .FirstOrDefault(File.Exists);
    }

    private static IEnumerable<string> VersionFolders(string root) =>
        Directory.Exists(root) ? Directory.GetDirectories(root).Select(folder => Path.Combine(folder, "bin")) : [];
}
