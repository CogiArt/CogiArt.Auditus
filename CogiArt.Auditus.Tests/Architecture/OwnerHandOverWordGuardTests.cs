// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// A release offers the server scripts to hand the sign-in over (the word in <c>deploy/app.conf</c>) only when it opens a session with an
/// emergency link; otherwise the owner would be locked out while the other app does not answer.
/// </summary>
[TestFixture]
public partial class OwnerHandOverWordGuardTests
{
    private const string Word = "owner-handover";

    [GeneratedRegex("^RELEASE_COMMANDS=(.*)$", RegexOptions.Multiline)]
    private static partial Regex Commands();

    [GeneratedRegex("^readonly move_word=\"([^\"]+)\"", RegexOptions.Multiline)]
    private static partial Regex ScriptWord();

    [Test]
    public void The_word_is_the_one_the_script_reads() =>
        ScriptWord().Match(ReadDeployFile("install-release.sh")).Groups[1].Value.ShouldBe(Word);

    [Test]
    public void A_release_that_offers_the_hand_over_opens_a_session_with_an_emergency_link()
    {
        var commands = Commands().Matches(ReadDeployFile("app.conf")).ShouldHaveSingleItem().Groups[1].Value;
        var offers = commands.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(Word);

        (!offers || Sessions().AcceptsEmergencyLink).ShouldBeTrue(
            $"'{Word}' is in RELEASE_COMMANDS, but AuditusSignInAppSessions accepts no emergency link.");
    }

    private static ISignInAppSessions Sessions()
    {
        var sessions = Substitute.For<IOwnerSessionRepository>();
        return new AuditusSignInAppSessions(
            Substitute.For<IOwnerAccountRepository>(),
            sessions,
            new DerivedOwnerSessionIssuer(sessions, TimeProvider.System),
            new EmergencyOwnerSessionIssuer(sessions, TimeProvider.System),
            new SignInEventRecorder(Substitute.For<ISignInEventRepository>(), TimeProvider.System, NullLogger<SignInEventRecorder>.Instance),
            TimeProvider.System);
    }

    private static string ReadDeployFile(string name) =>
        File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", name)).ReplaceLineEndings("\n");
}
