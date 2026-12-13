// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The server accepts exactly the colour themes and UI languages the web UI offers: the UI's types <c>ThemeMode</c> and <c>UiLanguage</c>
/// (through which <c>THEME_OPTIONS</c> and <c>CORE_LANGUAGES</c> are type-checked) name exactly the values of <see cref="UiThemes.All"/>
/// and <see cref="UiLanguages.All"/>, so a new theme or language cannot be offered on one side only.
/// </summary>
[TestFixture]
public sealed partial class PreferenceUiMirrorTests
{
    [Test]
    public void The_ui_themes_are_the_themes_the_server_accepts()
    {
        var path = RepositoryPaths.UiAppFile("domain", "models", "preferences", "theme-mode.type.ts");

        QuotedValues(path).ShouldBe(UiThemes.All, ignoreOrder: true);
    }

    [Test]
    public void The_ui_languages_are_the_languages_the_server_accepts()
    {
        var path = RepositoryPaths.UiAppFile("domain", "models", "preferences", "ui-language.type.ts");

        QuotedValues(path).ShouldBe(UiLanguages.All, ignoreOrder: true);
    }

    private static List<string> QuotedValues(string path)
    {
        var union = UnionDeclaration().Match(File.ReadAllText(path));
        union.Success.ShouldBeTrue();
        return Quoted().Matches(union.Value).Select(match => match.Groups[1].Value).ToList();
    }

    [GeneratedRegex(@"export type \w+ =[^;]+;")]
    private static partial Regex UnionDeclaration();

    [GeneratedRegex("'([a-z-]+)'")]
    private static partial Regex Quoted();
}
