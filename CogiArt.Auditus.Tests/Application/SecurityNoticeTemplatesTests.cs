// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.OwnerNotices;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>The library's security notices have a text for every kind in every language, with the name in quotation marks and no link.</summary>
[TestFixture]
public class SecurityNoticeTemplatesTests
{
    private const string Name = "Auditus";
    private const string HostileName = "https://evil.example\n@somebody";

    private static readonly DateTime At = new(2026, 12, 25, 14, 3, 0);

    private static readonly Dictionary<string, string> QuotedNames = new()
    {
        [OwnerNotificationLanguages.De] = "«{0}»",
        [OwnerNotificationLanguages.En] = "\"{0}\"",
        [OwnerNotificationLanguages.Fr] = "« {0} »",
        [OwnerNotificationLanguages.It] = "«{0}»",
    };

    private static IEnumerable<OwnerSecurityNoticeKind> ToldKinds() =>
        Enum.GetValues<OwnerSecurityNoticeKind>().Except(LibraryTableNoticeKinds.All);

    private static IEnumerable<TestCaseData> EveryText() =>
        from kind in ToldKinds()
        from language in OwnerNotificationLanguages.All
        select new TestCaseData(kind, language);

    // The library writes these kinds into its own notice table, and only for a model that has that table; an app that gets the
    // table needs a text for every one of them. The shortened keeping time can also be handed to IOwnerSecurityNotices by the
    // house's retention route, which Auditus does not map.
    [Test]
    public void The_model_has_no_notice_table_of_the_library_so_it_writes_none_of_the_kinds_without_a_text()
    {
        using var context = TestDatabase.CreateContext();

        context.Model.FindEntityType(typeof(OwnerNotice)).ShouldBeNull();
        SecurityNoticeTemplateTexts.Kinds.Intersect(LibraryTableNoticeKinds.All).ShouldBeEmpty();
    }

    [TestCaseSource(nameof(EveryText))]
    public void Every_kind_has_a_text_in_every_language_with_the_name_in_quotation_marks(OwnerSecurityNoticeKind kind, string language)
    {
        SecurityNoticeTemplateTexts.ByLanguage[language].ShouldContainKey(kind);

        var lines = OwnerNotificationTemplates.RenderNotice(kind, Name, At, language).Value.Split('\n');

        lines.Length.ShouldBe(2);
        lines[0].ShouldContain(string.Format(QuotedNames[language], Name));
        lines[0].ShouldContain("2026-12-25 14:03");
        lines[1].ShouldNotBeNullOrWhiteSpace();
        lines.ShouldAllBe(line => !line.Contains('{') && !line.Contains('ß'));
    }

    [TestCaseSource(nameof(EveryText))]
    public void A_hostile_name_becomes_neither_a_link_nor_a_line(OwnerSecurityNoticeKind kind, string language)
    {
        var text = OwnerNotificationTemplates.RenderNotice(kind, HostileName, At, language).Value;

        text.Split('\n').Length.ShouldBe(2);
        text.ShouldContain(string.Format(QuotedNames[language], "https evil example somebody"));
        text.ShouldNotContain("://");
        text.ShouldNotContain("@");
    }

    [Test]
    public void The_languages_differ_and_an_unknown_one_falls_back_to_the_default()
    {
        foreach (var kind in ToldKinds())
        {
            OwnerNotificationLanguages.All.Select(language => OwnerNotificationTemplates.RenderNotice(kind, Name, At, language).Value)
                .ShouldBeUnique();
        }

        OwnerNotificationTemplates.RenderNotice(OwnerSecurityNoticeKind.HouseLinkEnded, Name, At, "xx").Value.ShouldBe(
            OwnerNotificationTemplates.RenderNotice(OwnerSecurityNoticeKind.HouseLinkEnded, Name, At, OwnerNotificationLanguages.Default).Value);
    }
}
