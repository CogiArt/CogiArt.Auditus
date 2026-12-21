// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Enums;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The UI's type <c>SetupCodeSource</c> names exactly the values of the API enum the session state sends (as strings), so the setup page
/// cannot miss a source: a new one would otherwise fall back to the server hint, which names a server command a PC does not have.
/// </summary>
[TestFixture]
public sealed partial class SetupCodeSourceUiMirrorTests
{
    [Test]
    public void The_ui_union_names_every_enum_value_and_nothing_else()
    {
        var path = RepositoryPaths.UiAppFile("domain", "models", "session", "setup-code-source.type.ts");
        var union = UnionDeclaration().Match(File.ReadAllText(path));

        union.Success.ShouldBeTrue();
        Quoted().Matches(union.Value).Select(match => match.Groups[1].Value).ShouldBe(Enum.GetNames<SetupCodeSource>(), ignoreOrder: true);
    }

    [GeneratedRegex(@"export type \w+ =[^;]+;")]
    private static partial Regex UnionDeclaration();

    [GeneratedRegex("'([A-Za-z]+)'")]
    private static partial Regex Quoted();
}
