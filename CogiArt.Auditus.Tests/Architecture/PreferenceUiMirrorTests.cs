// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Preferences;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The server accepts exactly the colour themes and UI languages the web UI offers. Since slice 1 of the CogiArt.Common adoption the
/// server side is the library (<see cref="UiThemes.All"/>, <see cref="UiLanguages.All"/>, the languages Auditus passes as
/// <c>SupportedUiLanguages</c>) and the themes of the web UI are the library's <c>ThemeMode</c>. Auditus keeps its own UI type
/// <c>UiLanguage</c> for its domain and infrastructure layers (which may not import the library), so it must name exactly the values of
/// the library's UI type and of the server list; a new theme or language cannot be offered on one side only.
/// </summary>
[TestFixture]
public sealed partial class PreferenceUiMirrorTests
{
    private const string CommonUiProjectFolder = "CogiArt.Common.Ui";
    private const string SourceFolder = "src";

    [Test]
    public void The_ui_themes_are_the_themes_the_server_accepts()
    {
        QuotedValues(CommonUiFile("theme", "theme-mode.type.ts")).ShouldBe(UiThemes.All, ignoreOrder: true);
    }

    [Test]
    public void Auditus_ui_languages_are_the_languages_the_server_accepts()
    {
        var path = RepositoryPaths.UiAppFile("domain", "models", "preferences", "ui-language.type.ts");

        QuotedValues(path).ShouldBe(UiLanguages.All, ignoreOrder: true);
    }

    [Test]
    public void Auditus_ui_languages_are_the_languages_of_the_library_ui()
    {
        var path = RepositoryPaths.UiAppFile("domain", "models", "preferences", "ui-language.type.ts");

        QuotedValues(path).ShouldBe(QuotedValues(CommonUiFile("core", "ui-language.type.ts")), ignoreOrder: true);
    }

    private static string CommonUiFile(params string[] parts) =>
        Path.Combine([RepositoryPaths.CommonRoot(), CommonUiProjectFolder, SourceFolder, .. parts]);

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
