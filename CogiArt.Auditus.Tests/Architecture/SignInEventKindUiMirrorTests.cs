// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Enums;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The page of the sign-in log names every kind of the API enum, in every language, so a new kind of the log never shows as
/// "another step".
/// </summary>
[TestFixture]
public sealed partial class SignInEventKindUiMirrorTests
{
    private static readonly string[] Languages = ["de", "en", "fr", "it"];

    [Test]
    public void The_ui_has_a_key_for_every_kind_and_nothing_else() =>
        Keys().Keys.ShouldBe(Enum.GetNames<SignInEventKind>(), ignoreOrder: true);

    [Test]
    public void Every_language_has_a_text_for_every_key()
    {
        foreach (var language in Languages)
        {
            var path = RepositoryPaths.UiI18nFile(language);
            using var texts = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var key in Keys().Values)
            {
                texts.RootElement.TryGetProperty(key, out var text).ShouldBeTrue($"{language} {key}");
                text.GetString().ShouldNotBeNullOrWhiteSpace($"{language} {key}");
            }
        }
    }

    private static Dictionary<string, string> Keys()
    {
        var path = RepositoryPaths.UiAppFile("domain", "constants", "sign-in-event-keys.constants.ts");
        return Entry().Matches(File.ReadAllText(path))
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
    }

    [GeneratedRegex(@"^\s+([A-Za-z]+): '(profile\.sign-ins\.kind\.[a-z-]+)',", RegexOptions.Multiline)]
    private static partial Regex Entry();
}
