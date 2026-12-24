// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The move commands as the server script calls them: exact words on standard output, exit codes, and nothing of the message anywhere but
/// in the pipe. The steps themselves are covered by <see cref="OwnerMoveTests"/>.
/// </summary>
[TestFixture]
[Category("Integration")]
public class OwnerMoveCommandLineTests
{
    private const string Hash = "owner-move-cli-hash";
    private const string CodeHash = "owner-move-cli-code-hash";
    private const string UnknownMark = "a value of a later version";
    private const string Unreadable = "no number";
    private const string SetupCodePathKey = "Auditus:Deployment:SetupCodePath";
    private const string Ask = OwnerMoveCommandLine.AskHouseSwitch;
    private const string Confirm = OwnerMoveCommandLine.ConfirmSwitch;

    private static readonly string Secret = Base32.Encode(Encoding.ASCII.GetBytes("made-up-secret-20-by"));

    private string _folder = null!;
    private string _marker = null!;
    private string _codeFile = null!;
    private string _keyRing = null!;
    private StringWriter _output = null!;
    private StringWriter _error = null!;
    private MemoryStream _pipe = null!;
    private bool _isPipe;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Directory.CreateTempSubdirectory("auditus-move-cli-").FullName;
        _marker = Path.Combine(_folder, "marker");
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
        _keyRing = Path.Combine(_folder, "keyring");
        _isPipe = true;
        await SeedOwnerAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [TestCase("--move")]
    [TestCase("--reset-owner")]
    public void Other_arguments_are_no_move_command(string argument) => OwnerMoveCommandLine.IsRequested([argument]).ShouldBeFalse();

    [Test]
    public async Task A_wrong_call_never_starts_the_server_and_changes_nothing()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        string[][] calls =
        [
            ["--move-other"], ["--move-state=1"], ["--urls=http://localhost", "--move-state"], ["--move-state", Confirm], ["--move-begin", Ask],
            ["--move-commit"], ["--move-abort"], ["--move-abort", number.ToString("N")], ["--move-abort", $"{number}".ToUpperInvariant()],
            ["--move-abort", $"{number}", Confirm], ["--move-back", "--Confirm"], ["--move-back", Confirm, "--move-state"],
        ];

        foreach (var call in calls)
        {
            OwnerMoveCommandLine.IsRequested(call).ShouldBeTrue();
            (await RunAsync(call)).ShouldBe(OwnerMoveCommandLine.WrongCallExitCode, string.Join(' ', call));
            _output.ToString().ShouldBeEmpty();
        }

        (await ReadMarkAsync()).ShouldBe(OwnDoorMarks.MoveRunning);
    }

    [TestCase(null, "none")]
    [TestCase(OwnDoorMarks.MoveRunning, "running")]
    [TestCase(OwnDoorMarks.AtHouse, "moved")]
    public async Task The_state_names_the_word_and_the_number(string? mark, string word)
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(mark, mark is null ? null : number);

        (await RunAsync("--move-state")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error.ToString());

        Lines().ShouldBe(mark is null ? [$"state={word}"] : [$"state={word}", $"handover={number}"]);
    }

    [Test]
    public async Task Without_a_connection_the_state_says_so_only_when_asked()
    {
        (await RunAsync("--move-state", Ask)).ShouldBe(OwnerMoveCommandLine.SucceededExitCode);

        Lines().ShouldBe(["state=none", "house-link=none", "house-answer=none"]);
    }

    [Test]
    public async Task An_unknown_mark_has_no_state_word()
    {
        await OwnerMoveMark.SetAsync(UnknownMark, null);

        (await RunAsync("--move-state")).ShouldBe(OwnerMoveCommandLine.FailedExitCode);

        _output.ToString().ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_connection_no_move_begins()
    {
        (await RunAsync("--move-begin")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);

        _output.ToString().ShouldBeEmpty();
        _error.ToString().ShouldNotBeEmpty();
        (await ReadMarkAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_running_move_answers_its_number_again()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);

        (await RunAsync("--move-begin")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode);

        Lines().ShouldBe([$"handover={number}"]);
    }

    [Test]
    public async Task The_commit_needs_the_file_and_says_its_word()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        (await RunAsync("--move-commit", $"{number}")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);
        _output.ToString().ShouldBeEmpty();

        await File.WriteAllTextAsync(_marker, $"{number}\n");
        for (var call = 0; call < 2; call++)
        {
            (await RunAsync("--move-commit", $"{number}")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error.ToString());
            Lines().ShouldBe(["move-commit=done"]);
        }

        (await ReadMarkAsync()).ShouldBe(OwnDoorMarks.AtHouse);
    }

    [Test]
    public async Task The_abort_refuses_beside_the_file_and_says_its_word()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        await File.WriteAllTextAsync(_marker, Unreadable);
        (await RunAsync("--move-abort", $"{number}")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);
        _output.ToString().ShouldBeEmpty();

        File.Delete(_marker);
        (await RunAsync("--move-abort", $"{number}")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error.ToString());

        Lines().ShouldBe(["move-abort=done"]);
        (await ReadMarkAsync()).ShouldBeNull();
    }

    [Test]
    public async Task Without_confirmation_the_way_back_only_names_what_is_lost()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, Guid.NewGuid());

        (await RunAsync("--move-back")).ShouldBe(OwnerMoveCommandLine.WrongCallExitCode);

        foreach (var lost in new[] { "passkeys", "MCP tokens", "colour theme", "language" })
        {
            _output.ToString().ShouldContain(lost);
        }

        (await ReadMarkAsync()).ShouldBe(OwnDoorMarks.AtHouse);
    }

    [Test]
    public async Task The_way_back_ends_with_its_word_and_answers_the_same_again()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, number);
        await File.WriteAllTextAsync(_marker, $"{number}\n");
        await File.WriteAllTextAsync(_codeFile, "old-code");

        for (var call = 0; call < 2; call++)
        {
            (await RunAsync("--move-back", Confirm)).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error.ToString());
            Lines()[^1].ShouldBe("moved-back=done");
        }

        File.Exists(_codeFile).ShouldBeFalse();
        File.Exists(_marker).ShouldBeTrue();
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Nothing_to_take_back_is_a_refusal()
    {
        (await RunAsync("--move-back", Confirm)).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);

        _output.ToString().ShouldBeEmpty();
        (await ReadMarkAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_marker_file_without_a_number_names_the_command_that_replaces_it()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, Guid.NewGuid());
        await File.WriteAllTextAsync(_marker, Unreadable);
        await File.WriteAllTextAsync(_codeFile, "old-code");

        (await RunAsync("--move-back", Confirm)).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);

        _output.ToString().ShouldBeEmpty();
        var text = _error.ToString();
        foreach (var part in new[] { "uuidgen", "chown root:root", "chmod 0644", "mv -fT", SignInAtHouseMarker.FilePath, "--move-back --confirm" })
        {
            text.ShouldContain(part);
        }

        text.ShouldNotContain("delete", Case.Insensitive);
        File.Exists(_codeFile).ShouldBeTrue();

        await File.WriteAllTextAsync(_marker, $"{Guid.NewGuid()}\n");
        (await RunAsync("--move-back", Confirm)).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error.ToString());
    }

    [Test]
    public async Task The_export_refuses_before_it_reads_anything_when_the_output_is_no_pipe()
    {
        _isPipe = false;

        (await RunAsync("--move-export", "--ConnectionStrings:Default=Host=nowhere.invalid")).ShouldBe(OwnerMoveCommandLine.WrongCallExitCode);

        _pipe.Length.ShouldBe(0);
        _output.ToString().ShouldBeEmpty();
    }

    [Test]
    public async Task The_export_writes_the_message_only_while_the_move_runs()
    {
        (await RunAsync("--move-export")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);
        _pipe.Length.ShouldBe(0);

        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        (await RunAsync("--move-export")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error.ToString());

        var message = Encoding.UTF8.GetString(_pipe.ToArray());
        message.ShouldEndWith($"\nend {number}\n");
        message.ShouldContain(Hash);
        message.ShouldContain(CodeHash);
        message.ShouldContain(Secret);
        (_output.ToString() + _error.ToString()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_authenticator_secret_that_cannot_be_opened_writes_nothing_and_names_nothing()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, Guid.NewGuid());
        Directory.Delete(_keyRing, recursive: true);

        (await RunAsync("--move-export")).ShouldBe(OwnerMoveCommandLine.SecretClosedExitCode);

        _pipe.Length.ShouldBe(0);
        _output.ToString().ShouldBeEmpty();
        foreach (var secret in new[] { Hash, CodeHash, Secret })
        {
            _error.ToString().ShouldNotContain(secret);
        }
    }

    [Test]
    public async Task A_failure_names_only_its_type()
    {
        (await RunAsync("--move-state", "--ConnectionStrings:Default=Host=127.0.0.1;Port=1;Password=cli-password-marker"))
            .ShouldBe(OwnerMoveCommandLine.FailedExitCode);

        _output.ToString().ShouldBeEmpty();
        _error.ToString().ShouldNotContain("cli-password-marker");
        _error.ToString().ShouldNotContain("127.0.0.1");
    }

    private async Task<int> RunAsync(params string[] command)
    {
        (_output, _error, _pipe) = (new StringWriter(), new StringWriter(), new MemoryStream());
        var ownConnection = command.Any(argument => argument.StartsWith("--ConnectionStrings:", StringComparison.Ordinal));
        string[] args =
        [
            .. command,
            .. ownConnection ? Array.Empty<string>() : [TestDatabase.ConnectionArgument],
            $"--{DataProtectionSetup.KeyRingPathKey}={_keyRing}",
            $"--{SetupCodePathKey}={_codeFile}",
        ];
        return await OwnerMoveCommandLine.RunAsync(args, new OwnerMoveSurroundings(_output, _error, () => _isPipe, () => _pipe, _marker));
    }

    private string[] Lines() => _output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    private static async Task<string?> ReadMarkAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.OwnerAccounts.AsNoTracking().SingleAsync()).OwnDoorMark;
    }

    private async Task SeedOwnerAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [DataProtectionSetup.KeyRingPathKey] = _keyRing })
            .Build();
        await using var services = new ServiceCollection().AddLogging().AddAuditusDataProtection(configuration).BuildServiceProvider();
        var protector = new DataProtectionSecretProtector(services.GetRequiredService<IDataProtectionProvider>());
        var created = DateTime.UtcNow.AddDays(-1);
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = Hash,
            CreatedUtc = created,
            PasswordChangedUtc = created,
            ProtectedTotpSecret = protector.Protect(Secret),
            TotpEnrolledUtc = created,
        });
        context.OwnerRecoveryCodes.Add(new OwnerRecoveryCode
        {
            Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CodeHash = CodeHash, CreatedUtc = created,
        });
        await context.SaveChangesAsync();
    }
}
