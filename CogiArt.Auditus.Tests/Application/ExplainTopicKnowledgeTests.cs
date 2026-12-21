// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Tests.Architecture;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The explain icons of the web interface: every topic of the interface names a knowledge nugget the assistant really has, and the
/// nuggets that answer the icons say what the owner decided (the own application ids, the explain icon itself, the passes, the sign-in
/// locks).
/// </summary>
[TestFixture]
public class ExplainTopicKnowledgeTests
{
    private const string German = "de";
    private const string AskLabelKey = "common.explanation.ask-assistant";
    private const string MicrosoftQuestionKey = "assistant.explain.microsoft-app-id";
    private const string LiftButtonKey = "profile.passkeys.lift";
    private const int MinimumTopics = 30;
    private static readonly Regex KnowledgeName = new(@"knowledge:\s*'([a-z_]+)'", RegexOptions.CultureInvariant);

    private readonly AuditusKnowledgeCatalogue _knowledge = new();

    [Test]
    public void Every_topic_of_the_explain_icons_names_a_knowledge_nugget()
    {
        var source = File.ReadAllText(RepositoryPaths.UiAppFile("domain", "constants", "explain-topics.constants.ts"));
        var names = KnowledgeName.Matches(source).Select(match => match.Groups[1].Value).ToList();

        names.Count.ShouldBeGreaterThanOrEqualTo(MinimumTopics);
        names.Where(name => !_knowledge.TryParse(name, out _)).ShouldBeEmpty();
    }

    [Test]
    public void The_own_application_ids_nugget_separates_the_optional_microsoft_id_from_the_required_accesses()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.OwnApplicationIds);

        text.ShouldContain("Erweitert");
        text.ShouldContain("Eigene Anwendungs-ID");
        text.ShouldContain("Most owners never need an own id");
        text.ShouldContain("Standard verwenden");
        text.ShouldContain("every Microsoft mailbox has to sign in again");
        text.ShouldContain("Telegram: api_id and api_hash (required)");
        text.ShouldContain("Auditus ships none");
        text.ShouldContain("Slack: an own small app (required)");
        text.ShouldContain("Never pass the two values on");
        text.ShouldContain("never asks for an id, a hash, a token or a code");
    }

    [Test]
    public void The_explain_icon_nugget_quotes_the_tooltip_and_a_question_as_the_german_ui_has_them()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var label = german.RootElement.GetProperty(AskLabelKey).GetString()!;
        var question = german.RootElement.GetProperty(MicrosoftQuestionKey).GetString()!;
        var text = _knowledge.Read(AuditusKnowledgeTopic.ExplainButton);

        text.ShouldContain(label, Case.Sensitive);
        text.ShouldContain(question, Case.Sensitive);
        text.ShouldContain("never a value of a field");
        text.ShouldContain("above an open dialog");
    }

    [TestCase("profile.pending-changes.banner-title")]
    [TestCase("profile.pending-changes.not-me")]
    [TestCase("login.cancel-pending.title")]
    [TestCase("notifications.alerts-missing.title")]
    [TestCase("profile.pending-changes.notice.title")]
    [TestCase("profile.pending-changes.notice.not-you")]
    [TestCase("profile.pending-changes.notice.confirm")]
    public void The_announced_changes_nugget_quotes_the_german_ui(string key)
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var label = german.RootElement.GetProperty(key).GetString()!.TrimEnd('.');

        _knowledge.Read(AuditusKnowledgeTopic.AnnouncedChanges).ShouldContain(label, Case.Sensitive);
    }

    [Test]
    public void The_announced_changes_nugget_says_why_the_sign_in_page_has_no_cancel_and_where_the_link_goes()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AnnouncedChanges);

        text.ShouldContain("A normal sign-in already cancels");
        text.ShouldContain(OwnerNotificationRules.CancelChangesPath, Case.Sensitive);
        text.ShouldContain("15 minutes");
        text.ShouldContain("security alert");
    }

    [Test]
    public void The_page_the_security_alerts_link_to_is_a_route_of_the_web_interface()
    {
        var source = File.ReadAllText(RepositoryPaths.UiAppFile("domain", "constants", "app-paths.constants.ts"));

        source.ShouldContain($"CANCEL_CHANGES: '{OwnerNotificationRules.CancelChangesPath.TrimStart(OwnerNotificationRules.UrlPathSeparator)}'");
    }

    [Test]
    public void The_sign_in_locks_nugget_quotes_the_button_and_names_what_lifting_does_and_what_it_keeps()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var button = german.RootElement.GetProperty(LiftButtonKey).GetString()!;
        _knowledge.TryParse("sign_in_locks", out var topic).ShouldBeTrue();
        var text = _knowledge.Read(topic);

        text.ShouldContain($"«{button}»", Case.Sensitive);
        text.ShouldContain("5 wrong passwords within 15 minutes from one address");
        text.ShouldContain("10 wrong passwords within 24 hours");
        text.ShouldContain("at most 24 hours");
        text.ShouldContain("A lock of the password way never blocks a passkey");
        text.ShouldContain("Every lock ends by itself");
        text.ShouldContain("the doubling level included");
        text.ShouldContain("the app code, the password or a recovery code are not accepted");
        text.ShouldContain("It does not stop the guesser");
        text.ShouldContain("lifting does not touch it");
        text.ShouldContain("Nothing is lost by lifting");
    }

    [Test]
    public void The_passes_nugget_names_the_first_read_and_the_given_up_messages()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ReadingPasses);

        text.ShouldContain("Jetzt abrufen");
        text.ShouldContain("at most 50 messages from the 7 days before connecting");
        text.ShouldContain("failed in three passes in a row");
        text.ShouldContain("UID");
    }

    [Test]
    public void The_passes_nugget_points_to_the_command_icons()
    {
        _knowledge.Read(AuditusKnowledgeTopic.ReadingPasses).ShouldContain(_knowledge.NameOf(AuditusKnowledgeTopic.CommandIcons));
    }

    [Test]
    public void The_command_icons_nugget_names_every_symbol_of_the_vocabulary_with_its_one_meaning()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.CommandIcons);

        text.ShouldContain("The circling arrows (the symbol of the menu item \"Abruf\") only start a pass");
        text.ShouldContain("The magnifying glass looks something up and changes nothing");
        text.ShouldContain("The step back to the start begins a thing again from the beginning");
        text.ShouldContain("The cloud with an arrow down fetches a current list from a provider");
        text.ShouldContain("The arrow turning left puts an earlier or original value back");
        text.ShouldContain("a symbol never stands for two meanings");
    }
}
