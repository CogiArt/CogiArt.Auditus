// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Application.Assistant.Actions;
using CogiArt.Auditus.Api.Domain.Enums;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The card of the assistant names Auditus' own page for exactly the kinds the API refuses to confirm or undo from inside a page
/// of several apps, so none shows as merely failed there.
/// </summary>
[TestFixture]
public sealed partial class OwnPageActionKindUiMirrorTests
{
    [Test]
    public void The_ui_names_the_own_page_for_every_kind_that_needs_it_and_no_other()
    {
        var path = RepositoryPaths.UiAppFile(
            "presentation", "surface", "assistant-action-card", "assistant-action-own-page.constants.ts");
        var listed = Entry().Matches(File.ReadAllText(path)).Select(match => match.Groups[1].Value);

        listed.ShouldBe(
            Enum.GetValues<AssistantActionKind>().Where(AssistantActionClassTable.NeedsOwnPage).Select(kind => kind.ToString()),
            ignoreOrder: true);
    }

    [GeneratedRegex(@"^\s+([A-Za-z]+): ", RegexOptions.Multiline)]
    private static partial Regex Entry();
}
