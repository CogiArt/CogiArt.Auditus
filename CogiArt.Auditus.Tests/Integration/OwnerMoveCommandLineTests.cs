// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Common.Api.AppLink.Linked;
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
    private string _output = string.Empty;
    private string _error = string.Empty;
    private byte[] _written = [];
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
            _output.ShouldBeEmpty();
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

        (await RunAsync("--move-state")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error);

        string[] expected = mark is null ? [$"state={word}"] : [$"state={word}", $"handover={number}"];
        Lines().ShouldBe(expected);
    }

    [Test]
    public async Task Without_a_connection_the_state_says_so_only_when_asked()
    {
        (await RunAsync("--move-state", Ask)).ShouldBe(OwnerMoveCommandLine.SucceededExitCode);

        Lines().ShouldBe(["state=none", "house-link=none", "house-answer=none"]);
    }

    [Test]
    public async Task On_a_server_the_state_asks_the_house_as_well()
    {
        Directory.Delete(_keyRing, recursive: true);
        var server = InternetModeApiTests.InternetSettings(_codeFile, null)
            .Where(setting => setting.Value is not null && setting.Key != SetupCodePathKey)
            .Select(setting => $"--{setting.Key}={setting.Value}");

        (await RunAsync(["--move-state", Ask, .. server, "--Urls=http://unix:/run/auditus/api.sock"]))
            .ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error);

        Lines().ShouldBe(["state=none", "house-link=none", "house-answer=none"]);
    }

    [Test]
    public async Task A_connection_whose_secrets_do_not_open_is_named_and_asks_nobody()
    {
        await HouseSignInRows.SeedAsync(Guid.NewGuid(), DateTime.UtcNow);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<AppLinkSource>().ExecuteUpdateAsync(
                setters => setters.SetProperty(source => source.SameServerLinkId, source => source.LinkId));
        }

        (await RunAsync("--move-state", Ask)).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error);

        Lines().ShouldBe(["state=none", "house-link=paired", "house-answer=none"]);
    }

    [Test]
    public async Task An_unknown_mark_has_no_state_word()
    {
        await OwnerMoveMark.SetAsync(UnknownMark, null);

        (await RunAsync("--move-state")).ShouldBe(OwnerMoveCommandLine.FailedExitCode);

        _output.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_connection_no_move_begins()
    {
        (await RunAsync("--move-begin")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode, _error);

        _output.ShouldBeEmpty();
        _error.ShouldContain("not connected");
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
    public async Task A_refused_commit_leaves_the_move_running_and_never_advises_to_delete_the_file()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        (await RunAsync("--move-commit", $"{number}")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode, _error);
        _output.ShouldBeEmpty();
        _error.ShouldContain("marker file");

        await File.WriteAllTextAsync(_marker, $"{number}\n");
        (await RunAsync("--move-commit", $"{number}")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode, _error);

        _output.ShouldBeEmpty();
        _error.ShouldContain("not connected");
        _error.ShouldContain($"auditus-owner --move-commit {number}");
        _error.ShouldContain("auditus-owner --move-back --confirm");
        _error.ShouldContain("restart");
        _error.ShouldNotContain("delete");
        _error.ShouldNotContain("--move-abort");
        (await ReadMarkAsync()).ShouldBe(OwnDoorMarks.MoveRunning);
    }

    [Test]
    public async Task A_commit_that_is_done_says_its_word_again()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, number);

        (await RunAsync("--move-commit", $"{number}")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error);

        Lines().ShouldBe(["move-commit=done"]);
    }

    [Test]
    public async Task The_abort_refuses_beside_the_file_and_says_its_word()
    {
        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        await File.WriteAllTextAsync(_marker, Unreadable);
        (await RunAsync("--move-abort", $"{number}")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);
        _output.ShouldBeEmpty();

        File.Delete(_marker);
        (await RunAsync("--move-abort", $"{number}")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error);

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
            _output.ShouldContain(lost);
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
            (await RunAsync("--move-back", Confirm)).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error);
            Lines()[^1].ShouldBe("moved-back=done");
            _output.Contains("end its connection to Auditus there by hand", StringComparison.Ordinal).ShouldBe(call == 0);
            _output.Contains("paired with it anew", StringComparison.Ordinal).ShouldBe(call == 0);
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

        _output.ShouldBeEmpty();
        (await ReadMarkAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_marker_file_without_a_number_names_the_command_that_replaces_it()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse, Guid.NewGuid());
        await File.WriteAllTextAsync(_marker, Unreadable);
        await File.WriteAllTextAsync(_codeFile, "old-code");

        (await RunAsync("--move-back", Confirm)).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);

        _output.ShouldBeEmpty();
        var text = _error;
        foreach (var part in new[] { "uuidgen", "chown root:root", "chmod 0644", "mv -fT", SignInAtHouseMarker.FilePath, "--move-back --confirm" })
        {
            text.ShouldContain(part);
        }

        text.ShouldNotContain("delete", Case.Insensitive);
        File.Exists(_codeFile).ShouldBeTrue();

        await File.WriteAllTextAsync(_marker, $"{Guid.NewGuid()}\n");
        (await RunAsync("--move-back", Confirm)).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error);
    }

    [Test]
    public async Task The_export_refuses_before_it_reads_anything_when_the_output_is_no_pipe()
    {
        _isPipe = false;

        (await RunAsync("--move-export", "--ConnectionStrings:Default=Host=nowhere.invalid")).ShouldBe(OwnerMoveCommandLine.WrongCallExitCode);

        _written.Length.ShouldBe(0);
        _output.ShouldBeEmpty();
    }

    [Test]
    public async Task The_export_writes_the_message_only_while_the_move_runs()
    {
        (await RunAsync("--move-export")).ShouldBe(OwnerMoveCommandLine.RefusedExitCode);
        _written.Length.ShouldBe(0);

        var number = Guid.NewGuid();
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, number);
        (await RunAsync("--move-export")).ShouldBe(OwnerMoveCommandLine.SucceededExitCode, _error);

        var message = Encoding.UTF8.GetString(_written);
        message.ShouldEndWith($"\nend {number}\n");
        message.ShouldContain(Hash);
        message.ShouldContain(CodeHash);
        message.ShouldContain(Secret);
        (_output + _error).ShouldBeEmpty();
    }

    [Test]
    public async Task An_authenticator_secret_that_cannot_be_opened_writes_nothing_and_names_nothing()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning, Guid.NewGuid());
        Directory.Delete(_keyRing, recursive: true);

        (await RunAsync("--move-export")).ShouldBe(OwnerMoveCommandLine.SecretClosedExitCode);

        _written.Length.ShouldBe(0);
        _output.ShouldBeEmpty();
        foreach (var secret in new[] { Hash, CodeHash, Secret })
        {
            _error.ShouldNotContain(secret);
        }
    }

    [Test]
    public async Task A_failure_names_only_its_type()
    {
        (await RunAsync("--move-state", "--ConnectionStrings:Default=Host=127.0.0.1;Port=1;Password=cli-password-marker"))
            .ShouldBe(OwnerMoveCommandLine.FailedExitCode);

        _output.ShouldBeEmpty();
        _error.ShouldNotContain("cli-password-marker");
        _error.ShouldNotContain("127.0.0.1");
    }

    private async Task<int> RunAsync(params string[] command)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var pipe = new MemoryStream();
        var ownConnection = command.Any(argument => argument.StartsWith("--ConnectionStrings:", StringComparison.Ordinal));
        string[] args =
        [
            .. command,
            .. ownConnection ? Array.Empty<string>() : [TestDatabase.ConnectionArgument],
            $"--{DataProtectionSetup.KeyRingPathKey}={_keyRing}",
            $"--{SetupCodePathKey}={_codeFile}",
        ];
        var exit = await OwnerMoveCommandLine.RunAsync(args, new OwnerMoveSurroundings(output, error, () => _isPipe, () => pipe, _marker));
        (_output, _error, _written) = (output.ToString(), error.ToString(), pipe.ToArray());
        return exit;
    }

    private string[] Lines() => _output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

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
