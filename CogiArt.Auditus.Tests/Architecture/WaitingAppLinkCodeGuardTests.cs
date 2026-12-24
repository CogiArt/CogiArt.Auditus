// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// Whoever raises the credential version of the owner also ends the waiting link codes, in the same method and so in the same
/// transaction. Read from the source, method by method.
/// </summary>
[TestFixture]
public class WaitingAppLinkCodeGuardTests
{
    private const string Call = "VoidWaitingAppLinkCodesAsync(";
    private const string SameStatement = "DELETE FROM app_link_client WHERE state = 'Waiting'";

    private static readonly Regex MethodStart = new(@"^    (?=(public|private|internal|protected)\b)", RegexOptions.Multiline);

    private static readonly Regex Raise = new(@"(CredentialVersion|credential_version)\s*\+\s*1");

    [Test]
    public void Every_method_that_raises_the_credential_version_ends_the_waiting_codes()
    {
        var raising = RepositoryPaths.ApiSourceFiles()
            .Where(path => !path.Contains("Migrations", StringComparison.Ordinal))
            .SelectMany(path => MethodStart.Split(File.ReadAllText(path))
                .Where(method => Raise.IsMatch(method))
                .Select(method => (Path: RepositoryPaths.Relative(path), Method: method)))
            .ToList();

        raising.ShouldNotBeEmpty();
        raising
            .Where(found => !found.Method.Contains(Call, StringComparison.Ordinal) && !found.Method.Contains(SameStatement, StringComparison.Ordinal)).Select(found => found.Path).ShouldBeEmpty();
    }
}
