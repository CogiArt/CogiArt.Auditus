// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// <c>deploy/install-release.sh</c> ends the derived sessions by the stored numbers of their sign-in methods; those numbers and the table
/// are the ones of the code. The script spares them only for a release that says in <c>RELEASE</c> that it knows them, so
/// <c>deploy/build-release.sh</c> writes that line exactly when something opens them.
/// </summary>
[TestFixture]
public partial class DerivedSessionScriptGuardTests
{
    private const string Issuer = "DerivedOwnerSessionIssuer";
    private const string Registration = "SessionAuthenticationSetup.cs";

    [GeneratedRegex(@"UPDATE public\.(\w+) SET [\s\S]*?\bauth_method IN \((\d+(?:, \d+)*)\)")]
    private static partial Regex Update();

    [GeneratedRegex("^readonly derived_sessions_line=\"([^\"]+)\"", RegexOptions.Multiline)]
    private static partial Regex ReleaseWord();

    [Test]
    public void The_script_ends_the_sessions_of_the_methods_the_code_stores()
    {
        var update = Update().Matches(InstallReleaseScript.DerivedSessionsSql()).ShouldHaveSingleItem();

        update.Groups[1].Value.ShouldBe(OwnerSessionCheckConstraints.Table);
        update.Groups[2].Value.ShouldBe(
            string.Create(CultureInfo.InvariantCulture, $"{(short)OwnerAuthMethod.House}, {(short)OwnerAuthMethod.EmergencyLink}"));
    }

    [Test]
    public void A_release_says_that_it_knows_derived_sessions_exactly_when_something_opens_them()
    {
        var opened = RepositoryPaths.ApiSourceFiles()
            .Where(path => Path.GetFileName(path) is not (Issuer + ".cs" or Registration))
            .Any(path => File.ReadAllText(path).Contains(Issuer, StringComparison.Ordinal));
        var deploy = Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy");
        var word = ReleaseWord().Match(File.ReadAllText(Path.Combine(deploy, "install-release.sh"))).Groups[1].Value;

        word.ShouldNotBeEmpty();
        File.ReadAllLines(Path.Combine(deploy, "build-release.sh")).Contains($"{word} 1").ShouldBe(
            opened, $"The line '{word} 1' belongs next to 'after-restore 1' in build-release.sh as soon as {Issuer} has a caller.");
    }
}
