// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// No way checks a password, an authenticator code or a recovery code without asking <see cref="OwnDoor"/> first. One scan takes every
/// source file that uses the password hasher or a code check: it must ask, and ask before its first check. A second test starts from the
/// commands: every command that carries a password or a code has a handler that asks, unless it is on the list of secrets that are not
/// the owner's sign-in. Comments and XML documentation are ignored. Not caught: a check that reaches the stored hash or secret without
/// any of the named types, a second method of an asking file that does not ask itself, and the order of a check made through a field
/// named other than <c>hasher</c>, <c>secondFactor</c> or <c>check</c>.
/// </summary>
[TestFixture]
public partial class OwnDoorGuardTests
{
    private const string CommandsKey = "RELEASE_COMMANDS=";
    private const string IndicatorWord = "owner-mark";
    private const string AppConf = "app.conf";
    private const string CommandSuffix = "Command";

    private static readonly string[] Primitives =
    [
        "IOwnerPasswordHasher.cs", "AspNetOwnerPasswordHasher.cs", "OwnerSecondFactor.cs", "StepUpCodeCheck.cs", "Program.cs",
    ];

    private static readonly HashSet<string> SecretProperties = new(StringComparer.Ordinal)
    {
        "Password", "CurrentPassword", "NewPassword", "TotpCode", "RecoveryCode", "CurrentCode", "Code", "SetupCode",
    };

    private static readonly Dictionary<string, string> OtherSecrets = new(StringComparer.Ordinal)
    {
        ["ChangeSourceAccountPasswordCommand"] = "the password of a mailbox",
        ["SubmitTelegramCodeCommand"] = "the sign-in code of Telegram",
        ["SubmitTelegramPasswordCommand"] = "the password of a Telegram account",
    };

    // Files that name a type of the library's Auth namespaces which signs nobody in.
    private static readonly Dictionary<string, string> TypesOfTheLibraryWithoutASignIn = new(StringComparer.Ordinal)
    {
        ["AuditusEmergencyLinkCommandLine.cs"] = "using CogiArt.Common.Api.Auth.Maintenance;",
        ["AssistantActionsController.cs"] = "using CogiArt.Common.Api.Auth;",
        ["AuditusSessionRestriction.cs"] = "using CogiArt.Common.Api.Auth;",
        ["AuditusHouseProofGate.cs"] = "using CogiArt.Common.Api.Auth.Sessions;",
        ["KcEndpointKindPolicies.cs"] = "using CogiArt.Common.Api.Auth;",
    };

    [GeneratedRegex(@"\b(IOwnerPasswordHasher|OwnerSecondFactor|StepUpCodeCheck)\b|\bPasswordHasher<|\bTotp\s*\.\s*Match\b")]
    private static partial Regex CredentialType();

    [GeneratedRegex(@"\b(hasher|secondFactor|check)\s*\.\s*\w+\s*\(|\bOwnerSecondFactor\s*\.\s*\w+\s*\(|\bTotp\s*\.\s*Match\s*\(")]
    private static partial Regex CredentialCall();

    [GeneratedRegex(@"\bOwnDoor\s*\.\s*(IsOpen|AllowsSetup)\s*\(")]
    private static partial Regex Question();

    [GeneratedRegex(@"/\*[\s\S]*?\*/|^[ \t]*//[^\r\n]*", RegexOptions.Multiline)]
    private static partial Regex Comment();

    [Test]
    public void Every_file_that_checks_a_credential_asks_the_own_door_first()
    {
        var files = RepositoryPaths.ApiSourceFiles()
            .Where(path => !Primitives.Contains(Path.GetFileName(path)))
            .Where(path => CredentialType().IsMatch(Code(path)))
            .ToList();

        var offenders = files.Where(path => !AsksFirst(Code(path))).Select(RepositoryPaths.Relative).ToList();

        files.ShouldNotBeEmpty();
        offenders.ShouldBeEmpty(
            "These files check a password or a code without asking OwnDoor first. Ask OwnDoor.IsOpen (or AllowsSetup for a setup step) "
            + "before anything is counted, checked or stored.");
    }

    [Test]
    public void Every_command_with_a_password_or_code_has_a_handler_that_asks_the_own_door()
    {
        var commands = typeof(OwnDoor).Assembly.GetTypes()
            .Where(type => type.Name.EndsWith(CommandSuffix, StringComparison.Ordinal))
            .Where(type => type.GetProperties().Any(property =>
                property.PropertyType == typeof(string) && SecretProperties.Contains(property.Name)))
            .Select(type => type.Name)
            .ToList();
        var handlers = RepositoryPaths.ApiSourceFiles().ToLookup(path => Path.GetFileName(path), StringComparer.Ordinal);

        var offenders = commands
            .Where(command => !OtherSecrets.ContainsKey(command))
            .Where(command => !handlers[command + "Handler.cs"].Any(path => Question().IsMatch(Code(path))))
            .ToList();

        commands.ShouldContain("LoginOwnerCommand");
        commands.ShouldContain("StepUpOwnerCommand");
        offenders.ShouldBeEmpty(
            "The handlers of these commands do not ask OwnDoor. If the secret is not the owner's sign-in, add the command with a reason "
            + "to OtherSecrets in OwnDoorGuardTests.");
    }

    [Test]
    public void The_sign_in_of_the_common_library_is_not_used() =>
        RepositoryPaths.ApiSourceFiles()
            .Where(path => WithoutAllowedUsing(path).Contains("CogiArt.Common.Api.Auth", StringComparison.Ordinal))
            .Select(RepositoryPaths.Relative)
            .ShouldBeEmpty("A second sign-in would not ask OwnDoor.");

    // Only the one directive named here is taken out; any other use of the namespace in the same file is still reported.
    private static string WithoutAllowedUsing(string path) =>
        TypesOfTheLibraryWithoutASignIn.TryGetValue(Path.GetFileName(path), out var directive)
            ? Code(path).Replace(directive, string.Empty, StringComparison.Ordinal)
            : Code(path);

    [TestCase("CompletePasskeySignInCommandHandler.cs", "check.CheckAsync(")]
    [TestCase("PasskeyStepUpCommandHandler.cs", "check.CheckAsync(")]
    [TestCase("StartPasskeyStepUpCommandHandler.cs", "starter.StartAssertion(")]
    [TestCase("StartPasskeyRegistrationCommandHandler.cs", "starter.StartRegistration(")]
    [TestCase("RemovePasskeyCommandHandler.cs", "gate.PassOrAnnounceAsync(")]
    public void A_passkey_way_asks_first_whether_a_move_runs(string file, string firstStep)
    {
        var code = Code(RepositoryPaths.ApiSourceFiles().Single(path => Path.GetFileName(path) == file));

        code.ShouldContain("OwnDoor.IsMoving(");
        code.IndexOf("OwnDoor.IsMoving(", StringComparison.Ordinal).ShouldBeLessThan(code.IndexOf(firstStep, StringComparison.Ordinal));
    }

    [Test]
    public void The_passkey_ways_ask_only_whether_a_move_runs_and_never_whether_the_own_door_is_open()
    {
        var ways = RepositoryPaths.ApiSourceFiles()
            .Where(path => Path.GetFileName(path) is "CompletePasskeySignInCommandHandler.cs" or "PasskeyStepUpCommandHandler.cs")
            .Select(Code)
            .ToList();

        ways.Count.ShouldBe(2);
        ways.ShouldAllBe(code => !Question().IsMatch(code));
    }

    [Test]
    public void Every_store_of_a_passkey_or_its_session_asks_under_the_lock_whether_a_move_runs()
    {
        var passkeys = Code(RepositoryPaths.ApiSourceFiles().Single(path => Path.GetFileName(path) == "OwnerPasskeyRepository.cs"));
        var sessions = Code(RepositoryPaths.ApiSourceFiles().Single(path => Path.GetFileName(path) == "OwnerSessionRepository.cs"));

        passkeys.ShouldContain("OwnDoor.IsMoving(");
        sessions.ShouldContain("OwnDoor.AllowsNewSession(");
    }

    [Test]
    public void The_scripts_count_a_dead_link_as_a_marker_file_like_the_api()
    {
        var text = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", "install-release.sh"));

        text.ShouldContain($"readonly sign_in_marker=\"{SignInAtHouseMarker.FilePath}\"");
        text.ShouldContain("[[ -e \"$sign_in_marker\" || -L \"$sign_in_marker\" ]]");
        Regex.Matches(text, @"-e ""\$sign_in_marker""").Count.ShouldBe(1);
    }

    [Test]
    public void The_guard_reports_a_new_call_site_and_ignores_documentation()
    {
        AsksFirst("class A(IOwnerPasswordHasher hasher) { void B() => hasher.Verify(x, y); }").ShouldBeFalse();
        AsksFirst("class A(IOwnerPasswordHasher hasher) { void B() { hasher.Verify(x, y); OwnDoor.IsOpen(o); } }").ShouldBeFalse();
        AsksFirst("class A(IOwnerPasswordHasher hasher) { void B() { OwnDoor.IsOpen(o); hasher.Verify(x, y); } }").ShouldBeTrue();
        AsksFirst(WithoutComments("/// OwnDoor.IsOpen(o)\nclass A { void B() => hasher.Verify(x, y); }")).ShouldBeFalse();
    }

    [Test]
    public void The_release_names_the_mark_among_its_commands() =>
        File.ReadAllLines(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", AppConf))
            .Single(line => line.StartsWith(CommandsKey, StringComparison.Ordinal))[CommandsKey.Length..]
            .Split(' ')
            .ShouldContain(IndicatorWord);

    [TestCase("build-release.sh")]
    [TestCase("windows/build-windows-bundle.ps1")]
    public void The_delivered_build_carries_the_app_configuration(string script)
    {
        var text = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", script));

        text.ShouldContain(AppConf);
        text.ShouldNotContain("own-door-mark");
    }

    [Test]
    public void Every_source_of_link_codes_asks_the_own_door()
    {
        var sources = RepositoryPaths.ApiSourceFiles()
            .Where(path => Regex.IsMatch(Code(path), @"class\s+\w+[\s\S]*?:\s*ISharedAiProviderReader\b"))
            .ToList();

        sources.ShouldNotBeEmpty();
        sources.Where(path => !Code(path).Contains("OwnDoor.IsOpen(", StringComparison.Ordinal)).Select(RepositoryPaths.Relative)
            .ShouldBeEmpty("A new link code gives another app access, so its source asks OwnDoor.");
    }

    private static bool AsksFirst(string code)
    {
        var question = Question().Match(code);
        var call = CredentialCall().Match(code);
        return question.Success && (!call.Success || question.Index < call.Index);
    }

    private static string Code(string path) => WithoutComments(File.ReadAllText(path));

    private static string WithoutComments(string source) => Comment().Replace(source, string.Empty);
}
