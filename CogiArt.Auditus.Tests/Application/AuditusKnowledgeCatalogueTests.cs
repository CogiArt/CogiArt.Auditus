// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Tests.Architecture;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The knowledge nuggets of the assistant: one embedded English text per topic and no text without a topic, the names of the topics
/// as the model sees them, and the statements the owner decided on (what goes to the model, what pseudonymisation does not cover,
/// local models, the pipeline finding, the history).
/// </summary>
[TestFixture]
public class AuditusKnowledgeCatalogueTests
{
    private const string ResourcePrefix = "CogiArt.Auditus.Api.Knowledge.";
    private const string ResourceSuffix = ".md";
    private const int MaxNuggetChars = 4000;
    private const string German = "de";
    private const string DestinationPlaceholder = "{{destination}}";
    private const string HaltReleaseKey = "connection-test.halt-release";
    private const string SetupHelpQuestionKey = "setup-playbook.fallback.ask";
    private const string DoneTooltipKey = "notes.state.action-title.done";

    private static readonly string[] OwnerLabels =
    [
        "Bereithalten",
        "Das hat nicht geklappt",
        "So geht es weiter",
        "Details",
        "Trotzdem noch einmal versuchen",
        "Mein Postfach liegt bei Hostpoint",
    ];

    private readonly AuditusKnowledgeCatalogue _knowledge = new();

    [Test]
    public void Every_topic_has_a_nugget_and_every_nugget_a_topic()
    {
        var embedded = typeof(AuditusKnowledgeCatalogue).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Select(name => name[ResourcePrefix.Length..^ResourceSuffix.Length])
            .ToList();

        embedded.ShouldBe(Enum.GetNames<AuditusKnowledgeTopic>(), ignoreOrder: true);
        embedded.Distinct().Count().ShouldBe(embedded.Count);
    }

    [Test]
    public void The_nugget_on_connected_apps_says_what_travels_and_what_disconnecting_cannot_take_back()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ConnectedApps);

        text.ShouldContain("API key");
        text.ShouldContain("fresh sign-in");
        text.ShouldContain("10 minutes");
        text.ShouldContain("replace the keys at the providers");
    }

    [Test]
    public void The_nugget_on_signing_in_through_another_app_says_what_an_emergency_link_does_not_do()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SignInThroughAnotherApp);

        text.ShouldContain("emergency link");
        text.ShouldContain("connects no account, adds no AI model");
        text.ShouldContain("works again after the normal sign-in");
        text.ShouldContain("menu at the Auditus symbol at the top left");
    }

    [TestCaseSource(nameof(Topics))]
    public void A_nugget_is_a_short_text_that_is_not_blank(AuditusKnowledgeTopic topic)
    {
        var text = _knowledge.Read(topic);

        text.ShouldNotBeNullOrWhiteSpace();
        text.Length.ShouldBeLessThan(MaxNuggetChars);
    }

    [Test]
    public void The_topic_names_are_unique_lower_snake_case_and_found_again()
    {
        var names = Enum.GetValues<AuditusKnowledgeTopic>().Select(_knowledge.NameOf).ToList();

        names.Distinct().Count().ShouldBe(names.Count);
        names.ShouldAllBe(name => name.All(character => char.IsAsciiLetterLower(character) || character == '_'));
        foreach (var topic in Enum.GetValues<AuditusKnowledgeTopic>())
        {
            _knowledge.TryParse(_knowledge.NameOf(topic), out var parsed).ShouldBeTrue();
            parsed.ShouldBe(topic);
        }
    }

    [TestCase("WhatTheAssistantCanDo")]
    [TestCase("what_the_assistant_can_do ")]
    [TestCase("")]
    [TestCase("anything")]
    [TestCase("0")]
    public void A_name_that_is_not_a_topic_is_not_found(string name)
    {
        _knowledge.TryParse(name, out _).ShouldBeFalse();
    }

    [Test]
    public void The_nugget_on_the_data_to_the_model_states_the_limits_the_owner_decided_on()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.WhatGoesToTheModel);

        text.ShouldContain("never the original mail");
        text.ShouldContain("excluded from AI");
        text.ShouldContain("stay readable");
        text.ShouldContain("verified");
        text.ShouldContain("local");
        text.ShouldContain("mail processing");
        text.ShouldContain("The same masking applies there");
    }

    [Test]
    public void The_nugget_on_note_states_says_how_auditus_learns_that_a_mail_was_read()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.NotesAndStates);

        text.ShouldContain("never marks anything as read");
        text.ShouldContain("no longer in the inbox");
        text.ShouldContain("marked unread again");
        text.ShouldContain("at the next fetch");
        text.ShouldContain("stays open even when its mail is read or gone");
        text.ShouldContain("Mark read notes done automatically");
        text.ShouldContain("by itself");
        text.ShouldContain("never sees that word");
        text.ShouldContain("asks the mailbox nothing");
        text.ShouldContain("does not look yet");
        text.ShouldContain("deleted after 90 days");
    }

    [Test]
    public void The_pseudonymisation_nugget_says_it_is_always_on_for_a_cloud_model_cannot_be_switched_off_and_covers_the_mail_processing()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.Pseudonymisation);

        text.ShouldContain("local");
        text.ShouldContain("not");
        text.ShouldContain("the assistant and the mail processing");
        text.ShouldContain("a token that was not part of the message");
        text.ShouldContain("nobody can switch that off");
        text.ShouldContain("no setting");
        text.ShouldNotContain("including local models");
    }

    [Test]
    public void The_history_nugget_names_the_shared_setting_without_a_number_the_delete_command_the_plain_text_and_the_answer_formatting()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AssistantHistory);

        text.ShouldContain("set in the shared settings");
        text.ShouldNotContain("5 days");
        text.ShouldContain($"at most the newest {AssistantDefaults.MaxHistoryItemsRead} messages");
        text.ShouldContain("delete");
        text.ShouldContain("plain text");
        text.ShouldContain("simple formatting");
        text.ShouldContain("only its text and cannot be clicked");
    }

    [Test]
    public void The_never_sends_nugget_does_not_promise_more_than_it_is()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AuditusNeverSends);

        text.ShouldContain("never sends");
        text.ShouldContain("others");
    }

    [Test]
    public void Owner_notification_nugget_names_the_rules()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.OwnerNotifications);

        text.ShouldContain("22:00-07:00");
        text.ShouldContain("07:00");
        text.ShouldContain("2 hours");
        text.ShouldContain("3 hours");
        text.ShouldContain("the owner's own chat");
        text.ShouldContain("never names");
        text.ShouldContain("never reported");
        text.ShouldContain("once until it is resolved");
        text.ShouldContain("new token and a new pairing");
        text.ShouldContain("cannot send");
        text.ShouldContain("security_alerts");
        text.ShouldContain("/newbot");
        text.ShouldContain("never into the chat");
        text.ShouldContain("profile language");
    }

    [Test]
    public void The_never_sends_nugget_carries_the_owner_sentence()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AuditusNeverSends);

        text.ShouldContain("Auditus never sends anything through your accounts. Its only sending path is its own notification channel to you.");
        text.ShouldContain("only ever read from");
        text.ShouldContain("owner notifications");
    }

    [Test]
    public void The_budget_and_assistant_nuggets_name_the_notification_facts()
    {
        var budget = _knowledge.Read(AuditusKnowledgeTopic.TokenBudget);
        budget.ShouldContain("once that day");
        budget.ShouldContain("never reported");
        var assistant = _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo);
        assistant.ShouldContain(AssistantSkillNames.ListOwnerNotifications);
        assistant.ShouldContain("cannot send them");
    }

    [Test]
    public void The_actions_nugget_names_confirmation_undo_and_the_excluded_list()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AssistantActions);

        text.ShouldContain("check icon");
        text.ShouldContain("5 minutes");
        text.ShouldContain("Any other message cancels it");
        text.ShouldContain("no usable AI model) leaves the card open");
        text.ShouldContain("undo icon");
        text.ShouldContain("30 days");
        text.ShouldContain("changed meanwhile");
        text.ShouldContain("can never confirm");
        text.ShouldContain("never sends anything");
        text.ShouldContain("passwords");
        text.ShouldContain("AI is off");
        text.ShouldContain("does not stay under \"Done\" with the mark \"Read\", \"Moved\" or \"Deleted\"");
    }

    [Test]
    public void The_start_greeting_nugget_names_the_rules_the_owner_decided_on()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.StartGreeting);

        text.ShouldContain("first greeting of each installation day");
        text.ShouldContain("short");
        text.ShouldContain("never the model");
        text.ShouldContain("not part of the history");
        text.ShouldContain("Template only");
        text.ShouldContain("Off");
        text.ShouldContain("6 seconds");
        text.ShouldContain("400 characters");
        text.ShouldContain("Never a name");
        text.ShouldContain("not even the owner's");
        text.ShouldContain("same daily budget");
        text.ShouldContain("about 400 tokens");
        text.ShouldContain("excluded from AI");
        text.ShouldContain("notify-only");
        text.ShouldContain("play icon");
        text.ShouldContain("browser already allowed sound");
        text.ShouldContain("restart of Auditus");
        text.ShouldContain("channel setup guide");
        text.ShouldContain("never sent to the model");
    }

    [Test]
    public void The_other_nuggets_mention_the_start_greeting_where_it_changes_what_they_say()
    {
        _knowledge.Read(AuditusKnowledgeTopic.WhatGoesToTheModel).ShouldContain("The start greeting sends only counts");
        _knowledge.Read(AuditusKnowledgeTopic.TokenBudget).ShouldContain("The start greeting is one more small model call");
        _knowledge.Read(AuditusKnowledgeTopic.SpokenReplies).ShouldContain("The start greeting is the one text that is not an answer");
        _knowledge.Read(AuditusKnowledgeTopic.AssistantHistory).ShouldContain("The start greeting is never stored");
        _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo).ShouldContain("start greeting");
    }

    [TestCase(AuditusKnowledgeTopic.WhatTheAssistantCanDo)]
    [TestCase(AuditusKnowledgeTopic.AuditusNeverSends)]
    public void No_nugget_still_calls_the_assistant_read_only(AuditusKnowledgeTopic topic)
    {
        var text = _knowledge.Read(topic);

        text.ShouldNotContain("read-only");
        text.ShouldNotContain("It reads only");
        text.ShouldContain("assistant actions");
    }

    [TestCase(AuditusKnowledgeTopic.WhatGoesToTheModel)]
    [TestCase(AuditusKnowledgeTopic.Pseudonymisation)]
    public void The_local_rule_is_described_as_a_judgement_by_the_address_only_and_does_not_promise_a_closed_house(AuditusKnowledgeTopic topic)
    {
        var text = _knowledge.Read(topic);

        text.ShouldContain("judged by the address alone");
        text.ShouldContain("proxy");
        text.ShouldContain("DNS");
        text.ShouldNotContain("nothing leaves the house");
    }

    [Test]
    public void The_text_limit_stays_named_in_both_nuggets()
    {
        _knowledge.Read(AuditusKnowledgeTopic.WhatGoesToTheModel).ShouldContain("stay readable to the model");
        _knowledge.Read(AuditusKnowledgeTopic.Pseudonymisation).ShouldContain("stays readable to the model");
    }

    [TestCase(AuditusKnowledgeTopic.SpokenReplies)]
    [TestCase(AuditusKnowledgeTopic.MicrophoneInput)]
    public void The_speech_nuggets_name_the_local_only_rule(AuditusKnowledgeTopic topic)
    {
        var text = _knowledge.Read(topic);

        text.ShouldContain("Klacks.Stt");
        text.ShouldContain("never goes to the model provider");
        text.ShouldContain("never stored");
        text.ShouldNotContain("cloud voice available", Case.Insensitive);
    }

    [Test]
    public void The_spoken_replies_nugget_says_they_are_on_by_default_local_only_and_that_no_token_is_read()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SpokenReplies);

        text.ShouldContain("on by default");
        text.ShouldContain("no fallback to a cloud voice");
        text.ShouldContain("never read out");
        text.ShouldContain("computer-generated voice");
    }

    [Test]
    public void The_spoken_replies_nugget_explains_the_speaker_icon_below_each_finished_answer()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SpokenReplies);

        text.ShouldContain("small round speaker icon below its bubble");
        text.ShouldContain("Read this answer aloud");
        text.ShouldContain("stop icon while it speaks");
        text.ShouldContain("not while an answer is still coming");
        text.ShouldContain("One answer speaks at a time");
    }

    [Test]
    public void The_speech_models_nugget_says_they_are_loaded_only_on_the_owners_yes_and_where_the_licences_are()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SpeechModels);

        _knowledge.NameOf(AuditusKnowledgeTopic.SpeechModels).ShouldBe("speech_models");
        text.ShouldContain("Nobody installs them by hand");
        text.ShouldContain("nothing is downloaded without the owner's yes");
        text.ShouldContain("Modelle laden");
        text.ShouldContain("menu \"Modell\"");
        text.ShouldContain("Ribbon 1 is by OpenWhispr under AGPL-3.0");
        text.ShouldContain("every recording then leaves the owner's server");
        text.ShouldContain("never switches between local and cloud by itself");
        text.ShouldContain("a few minutes");
        text.ShouldContain("Sprachmodelle werden geladen …");
        text.ShouldContain("Without internet");
        text.ShouldContain("does not start the download again by itself");
        text.ShouldContain("CC-BY-4.0");
        text.ShouldContain("BigScience OpenRAIL-M");
        text.ShouldContain("use-based restrictions");
        text.ShouldContain("Lizenzen der verwendeten Bausteine");
        text.ShouldNotContain("accepted its licence");
        _knowledge.Read(AuditusKnowledgeTopic.SpokenReplies).ShouldContain("speech_models");
        _knowledge.Read(AuditusKnowledgeTopic.MicrophoneInput).ShouldContain("speech_models");
    }

    [Test]
    public void The_microphone_nugget_names_the_talk_mode_the_phone_the_limit_and_that_the_owner_sends()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.MicrophoneInput);

        text.ShouldContain("the icon switches the talk mode on and off");
        text.ShouldContain("hold the space bar and speak");
        text.ShouldContain("On a phone or tablet the icon itself records");
        text.ShouldContain("30 seconds");
        text.ShouldContain("only sent to the assistant when the owner sends it");
    }

    [Test]
    public void The_assistant_bar_nugget_names_the_bar_the_role_moving_folding_the_conversation_and_the_marker()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AssistantBar);

        _knowledge.NameOf(AuditusKnowledgeTopic.AssistantBar).ShouldBe("assistant_bar");
        text.ShouldContain("called Ianus");
        text.ShouldContain("its role in Auditus is called \"Auditus\"");
        text.ShouldContain("Ianus, role Auditus");
        text.ShouldContain("The assistant's own name does not appear in the bar");
        text.ShouldContain("10 pixels per press");
        text.ShouldContain("Home on the grip or a double click puts the bar back");
        text.ShouldContain("remembered on this device");
        text.ShouldContain("small round button with an ear");
        text.ShouldContain("not possible during a recording");
        text.ShouldContain("shows or hides the conversation");
        text.ShouldContain("Shift+Enter starts a new line");
        text.ShouldContain("hold the space bar and speak");
        text.ShouldContain("\"Nicht korrigiert\"");
        text.ShouldContain("until the text is sent");
    }

    [Test]
    public void The_ianus_bar_nugget_says_where_the_bar_is_what_stays_and_what_is_missing_there()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AssistantBarInIanus);

        _knowledge.NameOf(AuditusKnowledgeTopic.AssistantBarInIanus).ShouldBe("assistant_bar_in_ianus");
        text.ShouldContain("no Auditus page has an input bar of its own");
        text.ShouldContain("In a normal browser nothing changes");
        text.ShouldContain("The panel has no input");
        text.ShouldContain("a running recording stops, the typed text stays");
        text.ShouldContain("the start greeting, the explain icons");
        _knowledge.Read(AuditusKnowledgeTopic.AssistantBar).ShouldContain(_knowledge.NameOf(AuditusKnowledgeTopic.AssistantBarInIanus));
    }

    [Test]
    public void The_bar_is_found_from_what_the_assistant_can_do_and_from_the_microphone_nugget()
    {
        var name = _knowledge.NameOf(AuditusKnowledgeTopic.AssistantBar);

        _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo).ShouldContain(name);
        _knowledge.Read(AuditusKnowledgeTopic.MicrophoneInput).ShouldContain(name);
        _knowledge.Read(AuditusKnowledgeTopic.AssistantBar).ShouldContain(_knowledge.NameOf(AuditusKnowledgeTopic.MicrophoneInput));
    }

    [Test]
    public void The_microphone_nugget_explains_a_muted_or_missing_microphone_and_that_the_choice_is_kept()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.MicrophoneInput);

        text.ShouldContain("sends nothing and says so");
        text.ShouldContain("in the assistant bar one message says both");
        text.ShouldContain("Chrome and Edge report the mute");
        text.ShouldContain("Auditus cannot switch the mute itself");
        text.ShouldContain("the choice is kept");
        text.ShouldContain("name the missing microphone");
        text.ShouldContain("Only choosing \"System default\" in the card forgets it");
    }

    [Test]
    public void The_automatic_reading_nugget_says_it_is_on_by_default_with_its_interval_and_limits_and_that_a_change_needs_no_restart()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AutomaticReading);

        text.ShouldContain("on by default");
        text.ShouldContain("every 15 minutes");
        text.ShouldContain("5 to 1440 minutes");
        text.ShouldContain("without a restart");
        text.ShouldContain("end of the last pass");
        text.ShouldContain("server configuration");
        text.ShouldContain("Read automatically");
        text.ShouldContain("Read now");
    }

    [Test]
    public void Automatic_reading_is_an_action_that_the_owner_confirms_and_the_nuggets_say_so()
    {
        var actions = _knowledge.Read(AuditusKnowledgeTopic.AssistantActions);

        actions.ShouldContain(AssistantSkillNames.SetAutomaticReading);
        actions.ShouldContain(AssistantSkillNames.SetReadingInterval);
        actions.ShouldContain("Both directions need the owner");
        actions.ShouldContain("switched off by the server configuration");
        actions.ShouldNotContain("does not switch automatic reading");
        _knowledge.Read(AuditusKnowledgeTopic.AutomaticReading).ShouldContain("asks the assistant");
    }

    [Test]
    public void The_assistant_nugget_no_longer_speaks_of_polling_as_a_state_and_the_explain_skill_names_the_topic()
    {
        _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo).ShouldContain("whether automatic reading is on");
        _knowledge.TryParse("automatic_reading", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.AutomaticReading);
    }

    [Test]
    public void The_speech_facts_are_in_the_amended_nuggets()
    {
        _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo).ShouldContain("read its answers aloud");
        _knowledge.Read(AuditusKnowledgeTopic.WhatGoesToTheModel).ShouldContain("Speech never goes to the model provider");
        _knowledge.Read(AuditusKnowledgeTopic.Pseudonymisation).ShouldContain("spoken as \"unknown\"");
    }

    [Test]
    public void The_external_tools_nugget_names_the_rules_the_owner_decided_on()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ExternalAiTools);

        text.ShouldContain("off by default");
        text.ShouldContain("External AI tools (MCP)");
        text.ShouldContain("90 days");
        text.ShouldContain("at most 10");
        text.ShouldContain("revoke");
        text.ShouldContain("Masked by default");
        text.ShouldContain("NAME-0001");
        text.ShouldContain("notify-only");
        text.ShouldContain("excluded from AI");
        text.ShouldContain("can search for it");
        text.ShouldContain("reads only");
        text.ShouldContain("Claude Code");
        text.ShouldContain("mcp-remote");
        text.ShouldContain("ChatGPT and claude.ai cannot reach Auditus");
        text.ShouldContain("30 days");
        text.ShouldContain("24 hours");
        text.ShouldContain("eleven of the assistant's fourteen read skills");
        text.ShouldContain("the channel setup guide with its navigation skill and the setup playbook are left out");
        text.ShouldContain("leaves such an account out");
        text.ShouldContain("marked as foreign data");
        text.ShouldContain("20 failed sign-ins");
        text.ShouldContain("a valid token keeps working");
        text.ShouldNotContain("propos");
    }

    [Test]
    public void The_other_nuggets_tell_the_assistant_apart_from_a_connected_external_tool()
    {
        _knowledge.TryParse("external_ai_tools", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.ExternalAiTools);
        _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo).ShouldContain("external AI tool");
        _knowledge.Read(AuditusKnowledgeTopic.AuditusNeverSends).ShouldContain("external AI tool");
        _knowledge.Read(AuditusKnowledgeTopic.Pseudonymisation).ShouldContain("External AI tools");
        _knowledge.Read(AuditusKnowledgeTopic.Pseudonymisation).ShouldContain("also when the owner's own assistant uses a local model");
    }

    [Test]
    public void The_sign_in_nugget_names_the_internet_mode_facts_and_promises_nothing_that_is_not_built()
    {
        _knowledge.TryParse("sign_in_and_security", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.SignInAndSecurity);
        var text = _knowledge.Read(AuditusKnowledgeTopic.SignInAndSecurity);

        text.ShouldContain("Local mode (the default)");
        text.ShouldContain("Internet mode");
        text.ShouldContain("refuses to start");
        text.ShouldContain("one-time setup code");
        text.ShouldContain("setup-code.txt");
        text.ShouldContain("After 6 wrong codes the setup is blocked for 15 minutes");
        text.ShouldNotContain("a new one is made");
        text.ShouldContain("switched off in the internet mode");
        text.ShouldContain("stays closed to the public");
        text.ShouldContain("(security_alerts)");
        text.ShouldNotContain("Planned, not there yet");
        text.ShouldContain("(passkeys)");
        text.ShouldContain("never repeat one");
        text.ShouldContain("48 hours without use");
        text.ShouldContain("7 days after the sign-in");
        text.ShouldContain("ends only the session of this device");
        text.ShouldContain("Sign out everywhere");
        text.ShouldContain("A password change ends every other session");
        text.ShouldNotContain("a list of signed-in devices");
        text.ShouldContain("the brake survives a restart");
        text.ShouldContain("after 5 wrong passwords from one address, that address is refused for 15 minutes");
        text.ShouldContain("After 10 wrong passwords within 24 hours");
        text.ShouldContain("twice as long, at most 24 hours");
        text.ShouldContain("in the internet mode every further wrong password then locks it again");
        text.ShouldContain("its own brake per device");
        text.ShouldContain("\"Security: sign-ins\"");
        text.ShouldContain("kept 180 days");
        text.ShouldContain("The assistant cannot read this log");
        text.ShouldNotContain("refused for 5 minutes");
        text.ShouldNotContain("a sign-in log and");
        text.ShouldContain("two_factor_sign_in");
        text.ShouldNotContain("a code from an authenticator app together with the password, recovery codes");
    }

    [Test]
    public void The_two_factor_nugget_names_the_rules_of_delivery_l4()
    {
        _knowledge.TryParse("two_factor_sign_in", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.TwoFactorSignIn);
        var text = _knowledge.Read(AuditusKnowledgeTopic.TwoFactorSignIn);

        text.ShouldContain("In the local mode it is optional");
        text.ShouldContain("a passkey (recommended, see passkeys) or this app; the other can be added later");
        text.ShouldContain("refuses to start in the internet mode while the owner has neither");
        text.ShouldContain("can renew them under \"Authenticator app\" without connecting the app");
        text.ShouldContain("only after the owner enters one code from it");
        text.ShouldContain("10 recovery codes once");
        text.ShouldContain("only as hashes");
        text.ShouldContain("never says which one was wrong");
        text.ShouldContain("the same code is never accepted twice");
        text.ShouldContain("Each recovery code works once");
        text.ShouldContain("locked for 1 hour");
        text.ShouldContain("A wrong password never counts there");
        text.ShouldContain("New recovery codes make every earlier one useless");
        text.ShouldContain("within the last 15 minutes");
        text.ShouldContain("keeps the owner signed in");
        text.ShouldContain("A recovery code does not count for this");
        text.ShouldContain("only in the local mode");
        text.ShouldContain("ends every other signed-in session");
        text.ShouldContain("never repeat one");
        text.ShouldContain("(without the app: the passkey)");
    }

    [Test]
    public void The_nugget_on_providers_and_models_says_that_a_saved_key_switches_on_and_fetches_the_models()
    {
        _knowledge.TryParse("ai_providers_and_models", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.AiProvidersAndModels);
        var text = _knowledge.Read(AuditusKnowledgeTopic.AiProvidersAndModels);

        text.ShouldContain("switches the provider on");
        text.ShouldContain("also when it was switched off by hand");
        text.ShouldContain("tests its models at once");
        text.ShouldContain("refused the key");
        text.ShouldContain("never changes a default model the owner chose");
        text.ShouldContain("deepseek-flash");
        text.ShouldContain("DeepSeek, Qwen Cloud and Ollama come preset");
        text.ShouldContain("Qwen Cloud is preset with its Token Plan address");
        text.ShouldContain("A pay-as-you-go key needs the pay-as-you-go address");
        text.ShouldContain("has a key but is switched off");
        text.ShouldContain("daily token budget");
        _knowledge.Read(AuditusKnowledgeTopic.ProviderDiscovery).ShouldContain("switches it on");
    }

    [Test]
    public void The_provider_discovery_nugget_names_the_rules_of_the_web_search()
    {
        _knowledge.TryParse("provider_discovery", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.ProviderDiscovery);
        var text = _knowledge.Read(AuditusKnowledgeTopic.ProviderDiscovery);

        text.ShouldContain("fixed catalog");
        text.ShouldContain("sends no key");
        text.ShouldContain("only when the owner clicks");
        text.ShouldContain("never searches on its own");
        text.ShouldContain("default model");
        text.ShouldContain("DeepSeek or Anthropic");
        text.ShouldContain("deepseek-flash");
        text.ShouldContain("At most 3 web searches run per day");
        text.ShouldContain("daily token budget");
        text.ShouldContain("nothing of the owner's data");
        text.ShouldContain("never shown as found on the web");
        text.ShouldContain("unverified");
        text.ShouldContain("provider's own website");
        text.ShouldContain("never added automatically");
        text.ShouldContain("switched off and without a key");
        _knowledge.Read(AuditusKnowledgeTopic.TokenBudget).ShouldContain("provider discovery");
    }

    [Test]
    public void The_security_alert_nugget_names_the_rules_of_delivery_l10()
    {
        _knowledge.TryParse("security_alerts", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.SecurityAlerts);
        var text = _knowledge.Read(AuditusKnowledgeTopic.SecurityAlerts);

        text.ShouldContain("every successful sign-in");
        text.ShouldContain("A single wrong password");
        text.ShouldContain("also at night");
        text.ShouldContain("at most 5 messages about sign-ins and changes and at most 2 about locks per hour");
        text.ShouldContain("the alerts wait and go once a chat is paired again");
        text.ShouldContain("goes to the old chat before the change");
        text.ShouldContain("cannot silence security alerts");
        text.ShouldContain("older than 6 hours");
        text.ShouldContain("cannot read the sign-in log");
        _knowledge.Read(AuditusKnowledgeTopic.Passkeys).ShouldNotContain("planned");
        _knowledge.Read(AuditusKnowledgeTopic.AuditusNeverSends).ShouldNotContain("security events at sign-in are planned");
    }

    [Test]
    public void The_recovery_way_nugget_names_the_wait_and_how_to_cancel()
    {
        _knowledge.TryParse("recovery_way", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.RecoveryWay);
        var text = _knowledge.Read(AuditusKnowledgeTopic.RecoveryWay);

        text.ShouldContain("What waits 48 hours");
        text.ShouldContain("within the next 72 hours");
        text.ShouldContain("cannot do at all");
        text.ShouldContain("A passkey added in a restricted session waits 48 hours too");
        text.ShouldContain("sign in with a passkey he had before, or with the password and a code of the authenticator app");
        text.ShouldContain("the last resort is the reset on the server");
        text.ShouldContain("never folded into a summary");
        _knowledge.Read(AuditusKnowledgeTopic.Passkeys).ShouldNotContain("full access");
    }

    private static IEnumerable<AuditusKnowledgeTopic> Topics() => Enum.GetValues<AuditusKnowledgeTopic>();

    [Test]
    public void The_passkey_nugget_names_the_rules_of_delivery_l6()
    {
        _knowledge.TryParse("passkeys", out var topic).ShouldBeTrue();
        topic.ShouldBe(AuditusKnowledgeTopic.Passkeys);
        var text = _knowledge.Read(AuditusKnowledgeTopic.Passkeys);

        text.ShouldContain("The local mode has no passkeys");
        text.ShouldContain("The private key never leaves the device");
        text.ShouldContain("phishing-resistant");
        text.ShouldContain("within the last 15 minutes");
        text.ShouldContain("a passkey (recommended) or the authenticator app");
        text.ShouldContain("Without passkey support in the browser only the app is offered");
        text.ShouldNotContain("can be skipped");
        text.ShouldContain("tied to the host name");
        text.ShouldContain("Only a passkey can lift the locks");
        text.ShouldContain("A lock of the password way never blocks a passkey");
        text.ShouldContain("Removing a passkey ends every other signed-in session");
        text.ShouldContain("The last passkey can be removed only while the authenticator app is connected");
        text.ShouldContain("passkeys included");
        text.ShouldContain("add a second passkey or the app early");
    }

    [Test]
    public void The_channel_guide_nugget_says_the_assistant_creates_nothing_sees_no_credentials_and_names_the_mail_route()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupGuide);

        text.ShouldContain("never creates an account");
        text.ShouldContain("never sees");
        text.ShouldContain("choose Mail");
        text.ShouldContain("Kanal mit Hilfe hinzufügen");
        text.ShouldContain("the owner opens the confirmation page of his server himself");
    }

    [Test]
    public void The_guide_nugget_explains_the_wait_on_the_settings_the_close_icon_the_one_comeback_and_the_assistant_lead()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupGuide);

        text.ShouldContain("when he leaves that page or at the next start of Auditus");
        text.ShouldContain("On the settings page it opens once a default model is chosen there");
        text.ShouldContain("chosen kinds still open come ticked");
        text.ShouldContain("the close icon (X)");
        text.ShouldContain("comes back by itself once more at the next start of Auditus");
        text.ShouldContain("\"Überspringen\" (skip) drops a kind for good");
        text.ShouldContain(AssistantSkillNames.OpenChannelSetup);
        text.ShouldContain("\"weiter\"");
        _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo).ShouldContain(AssistantSkillNames.OpenChannelSetup);
        _knowledge.Read(AuditusKnowledgeTopic.StartGreeting).ShouldContain("never shows an out-of-date step");
    }

    [Test]
    public void The_guide_and_greeting_nuggets_explain_that_cancel_and_discard_drop_only_the_unfinished_guide()
    {
        var guide = _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupGuide);
        var tips = _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupTips);
        var greeting = _knowledge.Read(AuditusKnowledgeTopic.StartGreeting);

        guide.ShouldContain("The close icon (X) cancels the guide instead");
        tips.ShouldContain("\"Verwerfen\" (discard)");
        tips.ShouldContain("Cancelling never changes anything that already works");
        tips.ShouldContain("the Telegram notification bot");
        tips.ShouldContain("\"Später\" (later) only postpones");
        greeting.ShouldContain("\"Later\" (only this greeting) and \"Discard\" (drops the unfinished guide)");
    }

    [Test]
    public void The_assistant_nugget_names_the_channel_guide_skills()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo);

        text.ShouldContain(AssistantSkillNames.GetChannelSetup);
        text.ShouldContain(AssistantSkillNames.OpenAddAccount);
        text.ShouldContain("types his data there himself");
        text.ShouldContain("channel setup guide");
    }

    [Test]
    public void The_microsoft_nugget_says_the_sign_in_is_built_in_and_an_own_id_goes_under_advanced()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.MicrosoftMailbox);

        text.ShouldContain("built in");
        text.ShouldContain("never types the Microsoft password into Auditus");
        text.ShouldContain("Erweitert");
        text.ShouldContain("sign in again");
    }

    [Test]
    public void The_microsoft_nugget_explains_the_gear_of_the_open_icon_and_do_not_ask_again()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.MicrosoftMailbox);

        text.ShouldContain("second, separate sign-in");
        text.ShouldContain("small gear");
        text.ShouldContain("Nicht mehr fragen");
        text.ShouldContain("at the inbox, not the mail");
    }

    [Test]
    public void The_microsoft_nugget_says_a_rejected_application_id_also_shows_when_a_mail_is_opened()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.MicrosoftMailbox);

        text.ShouldContain("three places");
        text.ShouldContain("opens a mail from a note");
    }

    [Test]
    public void The_sources_nugget_points_to_the_built_in_microsoft_sign_in()
    {
        _knowledge.Read(AuditusKnowledgeTopic.Sources).ShouldContain("the Microsoft sign-in that is built into Auditus");
    }

    [Test]
    public void The_playbook_nugget_says_what_a_playbook_is_and_that_the_assistant_never_sees_credentials()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks);

        text.ShouldContain("fixed");
        text.ShouldContain("no model call");
        text.ShouldContain("never sees a password, a code or a token");
        text.ShouldContain(AssistantSkillNames.GetSetupPlaybook);
        text.ShouldContain("not verified");
        text.ShouldContain("Hostpoint");
        text.ShouldContain("switched off");
        text.ShouldContain("Erweitert");
    }

    [Test]
    public void The_mailbox_setup_nugget_names_the_mail_record_recognition_the_passwords_per_provider_and_the_connection_change()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.MailboxSetup);

        text.ShouldContain("mail exchanger records (MX)");
        text.ShouldContain("the address itself never leaves Auditus");
        text.ShouldContain("imap.mail.hostpoint.ch");
        text.ShouldContain("Proton Mail Bridge");
        text.ShouldContain("marks it as a guess");
        text.ShouldContain("2-Step Verification");
        text.ShouldContain("POP3/IMAP access");
        text.ShouldContain("only with two-factor authentication on");
        text.ShouldContain("no password at all");
        text.ShouldContain("stores them only when the test connects");
        text.ShouldContain("the stored one is kept");
        text.ShouldContain("never sends the stored password to another server");
        text.ShouldContain("name the provider's own rule instead of the general sentence about app passwords");
    }

    [Test]
    public void The_note_language_nugget_says_the_notes_follow_the_interface_until_the_owner_chose_and_old_notes_stay()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.NoteLanguage);

        text.ShouldContain("owner's language");
        text.ShouldContain("follows the language of the web interface");
        text.ShouldContain("right after the setup");
        text.ShouldContain("stored on the server");
        text.ShouldContain("every device");
        text.ShouldContain("no longer changes it");
        text.ShouldContain("never rewrites them");
    }

    [Test]
    public void The_assistant_nugget_names_the_playbook_skill()
    {
        _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo).ShouldContain(AssistantSkillNames.GetSetupPlaybook);
    }

    [Test]
    public void The_guide_nugget_says_that_the_bubble_shows_the_setup_playbook()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupGuide);

        text.ShouldContain("setup playbook");
        text.ShouldContain("Bereithalten");
    }

    [Test]
    public void The_guide_nugget_says_that_the_guide_stays_at_a_mailbox_until_its_connection_test_is_green()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupGuide);

        text.ShouldContain("until its connection test is green");
        text.ShouldNotContain("It is done even if the first reading of the new account fails");
        _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks).ShouldContain("until its connection test is green");
    }

    [Test]
    public void The_service_mail_links_nugget_names_the_four_cases_the_checked_mailboxes_the_vault_rule_and_the_stripped_addresses()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ServiceMailLinks);

        text.ShouldContain("Startseite; Absender nicht bestätigt");
        text.ShouldContain("It never fills a login");
        text.ShouldContain("only the warning note");
        text.ShouldContain("every service mail is \"sender not confirmed\"");
        text.ShouldContain("only for addresses at klacks-software.ch");
        text.ShouldContain("only for addresses at hotmail.com");
        text.ShouldContain("Sicherheitsseite von {Dienst} öffnen");
        text.ShouldContain("security@facebookmail.com");
        text.ShouldContain("older notes keep their state");
        text.ShouldContain("never takes a link from the text of a mail");
        text.ShouldContain("loses its query string and fragment");
        text.ShouldContain("best effort");
        _knowledge.Read(AuditusKnowledgeTopic.ChannelVault).ShouldContain(_knowledge.NameOf(AuditusKnowledgeTopic.ServiceMailLinks));
    }

    [Test]
    public void The_channel_vault_nugget_names_the_one_button_the_lost_password_the_service_mail_rule_and_the_limits()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelVault);

        text.ShouldContain("One button, no extra icon");
        text.ShouldContain("Auditus never does");
        text.ShouldContain("the extension icon shows \"!\"");
        text.ShouldContain("Mail öffnen");
        text.ShouldContain("never uses the vault");
        text.ShouldContain("Forgotten vault password = the vault is lost");
        text.ShouldContain("Tresor löschen");
        text.ShouldContain("no store listing");
        text.ShouldContain("works once within 10 minutes");
        text.ShouldContain("five wrong attempts");
        text.ShouldContain("at least 12 characters");
        text.ShouldContain("15 minutes");
        text.ShouldContain("100 logins");
        text.ShouldContain("10 paired browsers");
        text.ShouldContain("one-time codes");
        text.ShouldContain("older vault state");
        text.ShouldNotContain("key icon");
    }

    [Test]
    public void The_channel_vault_nugget_says_locked_or_idle_in_plain_words_and_points_to_the_download()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelVault);

        text.ShouldContain("when the computer is locked or idle");
        text.ShouldNotContain("locks or idles");
        text.ShouldContain("Erweiterung herunterladen (ZIP)");
        text.ShouldContain("channel_vault_extension");
        text.ShouldContain("Anmeldung hinzufügen");
        text.ShouldNotContain("npm");
        text.ShouldContain("copy icons in Auditus");
        text.ShouldContain("shows the new browser by itself");
    }

    [Test]
    public void The_channel_vault_nugget_explains_naming_pairing_each_computer_the_credentials_line_and_removing_a_disconnected_browser()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelVault);

        text.ShouldContain("names this computer");
        text.ShouldContain("cannot read its computer's name");
        text.ShouldContain("Each browser on each computer is paired once");
        text.ShouldContain("pen icon renames a browser");
        text.ShouldContain("Zugangsdaten");
        text.ShouldContain("not the number of browsers");
        text.ShouldContain("A disconnected browser stays listed until removed with the trash icon on its row");
        text.ShouldContain("an active one can only be disconnected");
    }

    [Test]
    public void The_channel_vault_extension_nugget_names_the_download_the_install_steps_the_manage_page_and_why_a_page_was_not_filled()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelVaultExtension);

        _knowledge.NameOf(AuditusKnowledgeTopic.ChannelVaultExtension).ShouldBe("channel_vault_extension");
        text.ShouldContain("Erweiterung herunterladen (ZIP)");
        text.ShouldContain("chrome://extensions");
        text.ShouldContain("can be removed from the list with the trash icon");
        text.ShouldContain("Entpackte Erweiterung laden\", not the search field");
        text.ShouldContain("manifest.json");
        text.ShouldContain("puzzle icon");
        text.ShouldContain("Was ist das?");
        text.ShouldContain("Anmeldung hinzufügen");
        text.ShouldContain("ask inside the page first");
        text.ShouldContain("no login is stored for this site");
        text.ShouldContain("a red × on the icon means \"not filled\", not \"locked\"");
        text.ShouldContain("the popup names the last outcome of the current tab");
        text.ShouldContain("the browser did not allow access");
        text.ShouldContain("Service Worker");
        text.ShouldContain("never a user name or password");
        text.ShouldContain("edit shows the stored password masked in the form; the eye icon reveals it");
        text.ShouldContain("opera://extensions");
        text.ShouldContain("about:debugging");
        text.ShouldContain("Temporäres Add-on laden");
        text.ShouldContain("signed by Mozilla");
    }

    [Test]
    public void The_channel_vault_extension_nugget_names_the_package_per_browser_and_what_to_do_when_the_extension_is_too_old()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelVaultExtension);

        text.ShouldContain("Firefox gets the Firefox package, Chrome, Edge, Opera and other Chromium browsers the Chromium package");
        text.ShouldContain("a small link below offers the other one");
        text.ShouldContain("the same Chromium package");
        text.ShouldNotContain("same zip");
        text.ShouldContain("Die Erweiterung ist zu alt für diesen Auditus-Server");
        text.ShouldContain("fills nothing");
        text.ShouldContain("The pairing stays");
        text.ShouldContain("last extension version");
        _knowledge.Read(AuditusKnowledgeTopic.ChannelVault).ShouldContain("the package for the browser in use");
        _knowledge.Read(AuditusKnowledgeTopic.ChannelVault).ShouldContain("A too old extension fills nothing until downloaded again");
        text.ShouldContain("Erweiterung ohne Versionsangabe: zu alt");
    }

    [Test]
    public void The_playbook_nugget_names_the_labels_of_a_failure_and_points_to_the_safety_net()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks);

        text.ShouldContain("Das hat nicht geklappt");
        text.ShouldContain("So geht es weiter");
        text.ShouldContain("Details");
        text.ShouldContain("when a setup playbook does not get further");
    }

    [Test]
    public void The_safety_net_nugget_says_that_every_error_kind_is_explained_and_codes_stand_under_details()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupSafetyNet);

        text.ShouldStartWith("# When a setup playbook does not get further");
        text.ShouldContain("Das hat nicht geklappt");
        text.ShouldContain("So geht es weiter");
        text.ShouldContain("Details");
        text.ShouldContain("every error kind");
        text.ShouldContain("no explanation for this yet");
    }

    [Test]
    public void The_playbook_nugget_names_the_sign_in_halt_and_its_deliberate_release()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks);

        text.ShouldContain("three times");
        text.ShouldContain("quarter of an hour");
        text.ShouldContain("without contacting the provider");
        text.ShouldContain("Trotzdem noch einmal versuchen");
    }

    [Test]
    public void The_safety_net_nugget_explains_the_sign_in_halt_in_full()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupSafetyNet);

        text.ShouldContain("three times");
        text.ShouldContain("lock the account");
        text.ShouldContain("quarter of an hour");
        text.ShouldContain("without contacting the provider");
        text.ShouldContain("Trotzdem noch einmal versuchen");
        text.ShouldContain("exactly one more try");
        text.ShouldContain("deleting and adding the account again does not reset it");
        text.ShouldContain("a restart of Auditus does");
        text.ShouldContain("Microsoft's own page");
    }

    [Test]
    public void The_playbook_nugget_says_when_the_free_ai_steps_in_and_that_its_uses_are_counted_without_content()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks);

        text.ShouldContain("four times");
        text.ShouldContain("only read skills and the navigation skill");
        text.ShouldContain("counted");
        text.ShouldContain("sent nowhere");
        text.ShouldContain("Without an AI key");
    }

    [Test]
    public void The_safety_net_nugget_explains_the_free_ai_in_full()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupSafetyNet);

        text.ShouldContain("four times in a row in the same step");
        text.ShouldContain("a success or another step starts the count again");
        text.ShouldContain("failed twice");
        text.ShouldContain("only read skills and the navigation skill");
        text.ShouldContain("types nothing, sends nothing and stores nothing");
        text.ShouldContain("never a password, a code or a token");
        text.ShouldContain("If it is not sure, it says so");
        text.ShouldContain("answered as always");
        text.ShouldContain("counted on this installation without any content");
        text.ShouldContain("sent nowhere");
        text.ShouldContain("Without an AI key there is no free AI");
    }

    [Test]
    public void The_model_nugget_names_what_a_setup_help_turn_adds()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.WhatGoesToTheModel);

        text.ShouldContain("setup playbook");
        text.ShouldContain("error codes");
        text.ShouldContain("never a credential");
    }

    [Test]
    public void The_playbook_nugget_covers_what_the_spec_demands()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks);

        text.ShouldContain("A playbook is");
        text.ShouldContain("never sees a password, a code or a token");
        text.ShouldContain("four times");
        text.ShouldContain("three times");
        text.ShouldContain("quarter of an hour");
    }

    [Test]
    public void The_microsoft_nugget_covers_what_the_spec_demands()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.MicrosoftMailbox);

        text.ShouldContain("built in");
        text.ShouldContain("Erweitert");
    }

    [Test]
    public void The_playbook_nugget_names_every_label_the_owner_sees()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks);

        foreach (var label in OwnerLabels)
        {
            text.ShouldContain(label, Case.Sensitive);
        }
    }

    [Test]
    public void The_nuggets_quote_the_release_and_the_question_to_the_assistant_as_the_german_ui_has_them()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var release = german.RootElement.GetProperty(HaltReleaseKey).GetString()!;
        var question = german.RootElement.GetProperty(SetupHelpQuestionKey).GetString()!;

        _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks).ShouldContain(release, Case.Sensitive);
        _knowledge.Read(AuditusKnowledgeTopic.SetupSafetyNet).ShouldContain(release, Case.Sensitive);
        _knowledge.Read(AuditusKnowledgeTopic.SetupSafetyNet).ShouldContain(question, Case.Sensitive);
    }

    [Test]
    public void The_safety_net_nugget_says_how_the_assistant_is_asked_and_what_happens_to_an_open_card()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.SetupSafetyNet);

        text.ShouldContain("The bubble asks for the owner");
        text.ShouldContain("the answer stands in the conversation");
        text.ShouldContain("An action card that was still open is dropped");
    }

    [Test]
    public void The_local_address_nugget_says_that_localhost_is_forwarded_and_browser_settings_stay()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.LocalAddress);

        text.ShouldContain("http://127.0.0.1:5080");
        text.ShouldContain("localhost is forwarded");
        text.ShouldContain("colour theme");
        text.ShouldContain("stay");
        text.ShouldContain("pair the browser extension again");
        _knowledge.NameOf(AuditusKnowledgeTopic.LocalAddress).ShouldBe("local_address");
    }

    [Test]
    public void The_channel_setup_tips_nugget_names_the_slack_steps_the_two_telegram_codes_and_the_microsoft_picker()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupTips);

        text.ShouldContain("Sign in to Slack in the browser first");
        text.ShouldContain("Paste a manifest");
        text.ShouldContain("YAML");
        text.ShouldContain("Slack CLI");
        text.ShouldContain("xoxp-");
        text.ShouldContain("Never the \"Bot User OAuth Token\" (xoxb-)");
        text.ShouldContain("do not create an app-level token");
        text.ShouldContain("Auditus Server (nur lesen)");
        text.ShouldContain("web login code");
        text.ShouldContain("usually five");
        text.ShouldContain("Nummer ändern");
        text.ShouldContain("no SMS will come");
        text.ShouldContain("does not guess");
        text.ShouldContain("Ihre Anforderung kann nicht abgeschlossen werden");
        _knowledge.NameOf(AuditusKnowledgeTopic.ChannelSetupTips).ShouldBe("channel_setup_tips");
    }

    [Test]
    public void The_notes_keyboard_nugget_names_the_focus_every_key_and_the_done_tooltip_as_the_german_ui_has_it()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var doneTooltip = german.RootElement.GetProperty(DoneTooltipKey).GetString()!;
        var text = _knowledge.Read(AuditusKnowledgeTopic.NotesKeyboard);

        _knowledge.NameOf(AuditusKnowledgeTopic.NotesKeyboard).ShouldBe("notes_keyboard");
        text.ShouldContain("single stop of the Tab key");
        text.ShouldContain("the same card still has the focus");
        text.ShouldContain("the next card gets the focus, or the previous one at the end");
        text.ShouldContain("Arrow up and down");
        text.ShouldContain("Home and End");
        text.ShouldContain("Enter twice: the first Enter moves the focus to the open icon");
        text.ShouldContain("the second Enter opens the note");
        text.ShouldContain("Holding Enter down never opens a note");
        text.ShouldContain("Esc on the open icon or another button of a card: back to the card");
        text.ShouldContain("E: marks the note done");
        text.ShouldContain("Delete (\"Entf\" on a German keyboard): marks the note done exactly like E");
        text.ShouldContain("Backspace does nothing");
        german.RootElement.GetProperty("notes.shortcuts.keys.done").GetString().ShouldBe("E / Entf");
        text.ShouldContain("R: back to \"Open\"");
        text.ShouldContain("P: keeps the note open");
        text.ShouldContain("?: shows a small overview");
        text.ShouldContain("while the owner types in a field");
        text.ShouldContain("only reacts to a real click, and the second Enter is one");
        text.ShouldContain(doneTooltip, Case.Sensitive);
        _knowledge.Read(AuditusKnowledgeTopic.NotesAndStates).ShouldContain("notes_keyboard");
    }

    [Test]
    public void The_answered_nugget_says_answered_counts_as_done_names_both_switches_and_the_check_on_return_as_the_german_ui_has_them()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var text = _knowledge.Read(AuditusKnowledgeTopic.MailAnsweredAndRecheck);

        _knowledge.NameOf(AuditusKnowledgeTopic.MailAnsweredAndRecheck).ShouldBe("mail_answered_and_recheck");
        german.RootElement.GetProperty("mailboxes.step-back-answered.label").GetString().ShouldBe("Beantwortete Notizen automatisch erledigen");
        german.RootElement.GetProperty("notes.state.reason.answered").GetString().ShouldBe("Beantwortet");
        german.RootElement.GetProperty("notes.state.reason.answered-task-open").GetString().ShouldBe("Beantwortet, Aufgabe offen");
        text.ShouldContain("Answered counts as done");
        text.ShouldContain("A forwarded mail is not answered");
        text.ShouldContain("Mark answered notes done automatically");
        text.ShouldContain("also when it has an expected action or a deadline");
        text.ShouldContain("\"Answered, task open\"");
        text.ShouldContain("only while both switches are off");
        text.ShouldContain("comes back to the Auditus tab");
        text.ShouldContain("Only notes opened in this tab are checked");
        text.ShouldContain("nothing changes and nothing is shown");
        text.ShouldContain("could not be checked yet");
        _knowledge.Read(AuditusKnowledgeTopic.NotesAndStates).ShouldContain("mail_answered_and_recheck");
    }

    [Test]
    public void The_speech_name_list_nugget_names_both_steps_the_switch_and_the_limits_as_the_german_ui_has_them()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var text = _knowledge.Read(AuditusKnowledgeTopic.SpeechNameListAndCorrection);

        _knowledge.NameOf(AuditusKnowledgeTopic.SpeechNameListAndCorrection).ShouldBe("speech_name_list_and_correction");
        german.RootElement.GetProperty("settings.speech.glossary.title").GetString().ShouldBe("Namensliste");
        german.RootElement.GetProperty("settings.speech.glossary.add").GetString().ShouldBe("Namen hinzufügen");
        german.RootElement.GetProperty("settings.speech.ai-correction.label").GetString().ShouldBe("KI-Korrektur nach der Aufnahme");
        text.ShouldContain("\"Namensliste\"");
        text.ShouldContain("\"Namen hinzufügen\"");
        text.ShouldContain("\"KI-Korrektur nach der Aufnahme\", on by default");
        text.ShouldContain("only as whole words or phrases");
        text.ShouldContain("never for the microphone test");
        text.ShouldContain("given as data, never as instructions");
        text.ShouldContain("the names of senders and accounts never go along");
        text.ShouldContain("notify-only mode or of messages excluded from AI are never used");
        text.ShouldContain("counts against the daily token budget");
        text.ShouldContain("share one budget of 3 seconds");
        text.ShouldContain("silently keeps the text of step 1");
        text.ShouldContain("never sent by itself");
        text.ShouldContain("never goes to the model provider");
        _knowledge.Read(AuditusKnowledgeTopic.MicrophoneInput).ShouldContain("speech_name_list_and_correction");
        _knowledge.Read(AuditusKnowledgeTopic.WhatGoesToTheModel).ShouldContain("speech_name_list_and_correction");
    }

    [Test]
    public void The_speech_cleanup_nugget_names_the_switch_the_button_the_hint_and_the_silent_fallback_as_the_german_ui_has_them()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var text = _knowledge.Read(AuditusKnowledgeTopic.SpeechCleanup);

        _knowledge.NameOf(AuditusKnowledgeTopic.SpeechCleanup).ShouldBe("speech_cleanup");
        german.RootElement.GetProperty("settings.speech.cleanup.label").GetString().ShouldBe("Diktat glätten (lokal)");
        german.RootElement.GetProperty("assistant.microphone.insert-original").GetString()!.ShouldStartWith("Original einsetzen");
        text.ShouldContain("\"Diktat glätten (lokal)\"");
        text.ShouldContain("\"Original einsetzen\"");
        text.ShouldContain("\"" + german.RootElement.GetProperty("settings.speech.cleanup.often-slow").GetString() + "\"");
        text.ShouldContain("off by default");
        text.ShouldContain("never in the settings page");
        text.ShouldContain("never to a cloud");
        text.ShouldContain("share one budget of 3 seconds");
        text.ShouldContain("exactly what it does without the switch");
        text.ShouldContain("never switches the smoothing off by itself");
        text.ShouldContain("never smooths");
        _knowledge.Read(AuditusKnowledgeTopic.MicrophoneInput).ShouldContain("speech_cleanup");
        _knowledge.Read(AuditusKnowledgeTopic.SpeechNameListAndCorrection).ShouldContain("speech_cleanup");
    }

    [Test]
    public void The_sender_block_nugget_names_the_icon_the_card_the_default_of_one_address_and_that_forged_mail_always_shows()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var text = _knowledge.Read(AuditusKnowledgeTopic.SenderBlockRules);

        _knowledge.NameOf(AuditusKnowledgeTopic.SenderBlockRules).ShouldBe("sender_block_rules");
        foreach (var label in new[]
                 {
                     "Solche nicht mehr in Auditus", "Ausgeblendete Absender", "Wort im Betreff (freiwillig)", "Ganze Domain ausblenden",
                     "Diese Notiz als erledigt markieren",
                 })
        {
            text.ShouldContain($"\"{label}\"");
            german.RootElement.EnumerateObject().Select(property => property.Value.GetString()).ShouldContain(label);
        }

        text.ShouldContain("Auditus never writes to the mailbox");
        text.ShouldContain("By default only the one exact address is hidden");
        text.ShouldContain("never goes to the AI, so it costs no tokens");
        text.ShouldContain("before any model call");
        text.ShouldContain("Notes that already exist stay");
        text.ShouldContain("the fraud warning note always appears");
        text.ShouldContain("security alerts (Telegram) are not mail");
        text.ShouldContain("does not bring back mails it hid earlier");
        text.ShouldContain("needs a normal sign-in");
        text.ShouldContain("The assistant cannot make, change or delete a rule");
        text.ShouldContain("messengers are not covered yet");
        _knowledge.Read(AuditusKnowledgeTopic.WhatTheAssistantCanDo).ShouldContain("sender_block_rules");
        _knowledge.Read(AuditusKnowledgeTopic.WhatGoesToTheModel).ShouldContain("sender_block_rules");
    }

    [Test]
    public void The_briefing_nugget_names_the_labels_the_pause_the_same_call_and_what_never_appears()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var text = _knowledge.Read(AuditusKnowledgeTopic.Briefing);

        _knowledge.NameOf(AuditusKnowledgeTopic.Briefing).ShouldBe("briefing");
        foreach (var label in new[] { "Überblick", "Überblick-Satz beim Verdichten schreiben", "Überblick anbieten nach (Stunden)", "Alle gesehen" })
        {
            text.ShouldContain($"\"{label}\"");
            german.RootElement.EnumerateObject().Select(property => property.Value.GetString()).ShouldContain(label);
        }

        text.ShouldContain("default 3 hours");
        text.ShouldContain("stored on the server, not in the browser");
        text.ShouldContain("same model call that writes the note: no extra call");
        text.ShouldContain("the note itself is never lost");
        text.ShouldContain("Building the overview calls no model at all");
        text.ShouldContain("excluded from AI");
        text.ShouldContain("already done");
        text.ShouldContain("does not read the briefing sentences");
    }

    [Test]
    public void The_notes_nugget_says_the_filters_stay_across_pages_but_not_across_a_reload()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.NotesAndStates);

        text.ShouldContain("stay while the owner visits other pages and comes back");
        text.ShouldContain("a reload or another device starts fresh");
    }

    [Test]
    public void The_automatic_reading_nugget_says_the_ring_turns_only_while_a_pass_runs()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.AutomaticReading);

        text.ShouldContain("says \"läuft\" only while a pass really runs");
        text.ShouldContain("stands still and says \"bereit\"");
        text.ShouldContain("the time of the next automatic pass");
    }

    [Test]
    public void The_guide_nugget_says_there_is_no_closing_card_and_names_what_is_left_in_one_line()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupGuide);

        text.ShouldContain("no closing card");
        text.ShouldContain("Später kannst du noch");
        text.ShouldContain("next click or key");
        text.ShouldContain("Tab, Shift and other focus moves keep it");
        text.ShouldNotContain("At the end it names what is connected and what was skipped");
    }

    [Test]
    public void The_greeting_nugget_says_the_bubble_goes_away_by_itself_but_not_while_read_or_asking()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.StartGreeting);

        text.ShouldContain("goes away by itself 15 seconds after it is shown");
        text.ShouldContain("never while it is read, still asks something, or the pointer or the keyboard focus is on it");
    }

    [Test]
    public void The_microsoft_nugget_names_the_copy_and_open_button_and_the_account_picker_quirk()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.MicrosoftMailbox);

        text.ShouldContain("Code kopieren und Microsoft öffnen");
        text.ShouldContain("Microsoft does not offer that");
        text.ShouldContain("Ihre Anforderung kann nicht abgeschlossen werden");
        text.ShouldContain("typing the address by hand works");
        text.ShouldContain("also when Auditus could not check the mailbox yet");
        text.ShouldContain("the dialog was closed while Microsoft confirmed");
        text.ShouldContain("the channel guide moves on only after that offer");
    }

    [Test]
    public void The_approved_private_destinations_nugget_names_the_card_the_rule_for_names_the_port_rule_and_who_may_change_the_list()
    {
        using var german = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(German)));
        var text = _knowledge.Read(AuditusKnowledgeTopic.ApprovedPrivateDestinations);

        _knowledge.NameOf(AuditusKnowledgeTopic.ApprovedPrivateDestinations).ShouldBe("approved_private_destinations");
        foreach (var key in new[]
                 {
                     "settings.section.accounts", "settings.private-destinations.title", "settings.private-destinations.destination",
                     "settings.private-destinations.port", "settings.private-destinations.note", "settings.private-destinations.check",
                     "profile.sign-ins.kind.private-destinations-changed",
                 })
        {
            text.ShouldContain($"\"{german.RootElement.GetProperty(key).GetString()}\"", Case.Sensitive, key);
        }

        var approve = german.RootElement.GetProperty("settings.private-destinations.approve-named").GetString()!
            .Replace(DestinationPlaceholder, "<address>", StringComparison.Ordinal);
        text.ShouldContain($"\"{approve}\"", Case.Sensitive);

        german.RootElement.GetProperty("settings.private-destinations.title").GetString().ShouldBe("Freigegebene private Ziele");

        text.ShouldContain("applies only to Auditus on a server");
        text.ShouldContain("is refused unless the owner approved it");
        text.ShouldContain("A name itself is never stored, only addresses and networks");
        text.ShouldContain("can only be approved together with a port");
        text.ShouldContain("never covers the server's own addresses");
        text.ShouldContain("169.254.169.254");
        text.ShouldContain($"at most {PrivateDestinationLimits.MaxEntries} entries");
        text.ShouldContain("need a normal sign-in that is not older than 15 minutes");
        text.ShouldContain("a session signed in with a recovery code cannot change the list");
        text.ShouldContain("sent as a security message");
        text.ShouldContain("The assistant cannot change the list");
        text.ShouldContain("the same whether a port there is open or closed");
        _knowledge.Read(AuditusKnowledgeTopic.MailboxSetup).ShouldContain("approved_private_destinations");
        _knowledge.Read(AuditusKnowledgeTopic.AiProvidersAndModels).ShouldContain("approved_private_destinations");
        _knowledge.Read(AuditusKnowledgeTopic.Pseudonymisation).ShouldContain("approved_private_destinations");
    }

    [Test]
    public void The_liability_nugget_carries_the_whole_notice_where_it_stands_and_that_nothing_is_to_be_accepted()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.LiabilityAndWarranty);

        text.ShouldContain("free of charge and without any warranty");
        text.ShouldContain("AGPL-3.0-only licence (sections 15 and 16)");
        text.ShouldContain("to the extent permitted by law");
        text.ShouldContain("intent and gross negligence remains unaffected");
        text.ShouldContain("can be wrong or incomplete, including deadlines and importance");
        text.ShouldContain("no guarantee that Auditus captures every message");
        text.ShouldContain("does not replace reading important messages in the original");
        text.ShouldContain("responsible for backing up the data and sign-ins");
        text.ShouldContain("first setup");
        text.ShouldContain("Haftung für die Software Auditus");
        text.ShouldContain("Liability for the Auditus software");
        text.ShouldContain("Responsabilité pour le logiciel Auditus");
        text.ShouldContain("Responsabilità per il software Auditus");
        text.ShouldContain("nothing to tick or accept");
        text.ShouldContain("do not widen, soften or add to it");
        text.ShouldNotContain("Klacksy");
    }

    [Test]
    public void The_channel_plugins_nugget_explains_the_life_of_a_plugin_its_accounts_the_errors_and_what_is_not_possible_yet()
    {
        _knowledge.NameOf(AuditusKnowledgeTopic.ChannelPlugins).ShouldBe("channel_plugins");
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelPlugins);

        text.ShouldContain("only reads what is addressed to the owner");
        text.ShouldContain("Kanal-Plugins");
        text.ShouldContain("shows a preview and stores nothing yet");
        text.ShouldContain("keeps its switch");
        text.ShouldContain("Delete is refused while accounts use the plugin");
        text.ShouldContain("not older than 15 minutes");
        text.ShouldContain("security alert");
        text.ShouldContain("never installs or changes a plugin");
        text.ShouldContain("before it stores anything");
        text.ShouldContain("starts notify-only, without AI");
        text.ShouldContain("Only the owner switches an account to Distill mode");
        text.ShouldContain("only when it belongs to the same user");
        foreach (var code in new[]
                 {
                     SourceAccountErrors.PluginMissing, SourceAccountErrors.PluginFailed, SourceAccountErrors.PluginUnavailable,
                     SourceAccountErrors.PluginRateLimited, SourceAccountErrors.PluginTimeLimit,
                 })
        {
            text.ShouldContain($"- {code}:");
        }

        text.ShouldContain("stores no messages and keeps the old state");
        text.ShouldContain("sign-in flow of the service");
        text.ShouldContain("live connections");
        text.ShouldContain("end-to-end encrypted");
        text.ShouldContain("servers in the own network");
        text.ShouldContain("written in TypeScript");
        text.ShouldContain("CogiArt.Auditus.PluginKit");
        text.ShouldContain("planned and not public");
        text.ShouldContain("languages may follow later");
        text.ShouldContain(_knowledge.NameOf(AuditusKnowledgeTopic.ChannelPluginSafety));
    }

    [Test]
    public void The_channel_plugin_safety_nugget_names_the_preview_what_protects_and_what_does_not()
    {
        _knowledge.NameOf(AuditusKnowledgeTopic.ChannelPluginSafety).ShouldBe("channel_plugin_safety");
        var text = _knowledge.Read(AuditusKnowledgeTopic.ChannelPluginSafety);

        text.ShouldContain("nothing is stored until the owner confirms");
        text.ShouldContain("every request that uses POST");
        text.ShouldContain("How to judge it");
        text.ShouldContain("every package shows as unsigned");
        text.ShouldContain("never what it does");
        text.ShouldContain("closed environment");
        text.ShouldContain("HTTPS only, no redirect, no cookies, no proxy, never an address in a private network");
        text.ShouldContain("the script never sees it");
        text.ShouldContain("A plugin sees the messages of its channel");
        text.ShouldContain("pass on what it reads to the addresses it names");
        text.ShouldContain("POST cannot be proven read-only");
        text.ShouldContain("not caught");
        text.ShouldContain(_knowledge.NameOf(AuditusKnowledgeTopic.ChannelPlugins));
    }

    [Test]
    public void The_channel_plugins_are_named_in_the_nuggets_on_sources_the_guide_alerts_the_recovery_way_and_the_mode()
    {
        var plugins = _knowledge.NameOf(AuditusKnowledgeTopic.ChannelPlugins);

        _knowledge.Read(AuditusKnowledgeTopic.Sources).ShouldContain("Channel plugins:");
        _knowledge.Read(AuditusKnowledgeTopic.Sources).ShouldContain(plugins);
        _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupGuide).ShouldContain("Channel plugins are not in the guide");
        _knowledge.Read(AuditusKnowledgeTopic.ChannelSetupGuide).ShouldContain(plugins);
        _knowledge.Read(AuditusKnowledgeTopic.SecurityAlerts).ShouldContain("a channel plugin installed, updated, switched on or off or deleted");
        _knowledge.Read(AuditusKnowledgeTopic.RecoveryWay).ShouldContain("install, update, switch or delete a channel plugin");
        _knowledge.Read(AuditusKnowledgeTopic.AiExclusionAndNotifyOnly).ShouldContain("A channel plugin account starts in notify-only mode too");
        _knowledge.Read(AuditusKnowledgeTopic.ApprovedPrivateDestinations).ShouldContain("Telegram and channel plugins are always on the internet");
        _knowledge.Read(AuditusKnowledgeTopic.SetupPlaybooks).ShouldContain("channel plugin accounts have none");
    }

    [Test]
    public void The_windows_nugget_names_the_setup_the_start_menu_the_setup_code_and_its_reason_the_folders_and_the_reset_and_claims_no_updater()
    {
        var text = _knowledge.Read(AuditusKnowledgeTopic.WindowsInstallation);

        text.ShouldContain("choose \"Auditus\"");
        text.ShouldContain("one-time setup code in the link");
        text.ShouldContain("another user of the same PC could set up the owner account first");
        text.ShouldContain("open Auditus from the Windows Start menu, do exactly that");
        text.ShouldContain("Windows asks once for permission as administrator");
        text.ShouldContain("the browser never runs as administrator");
        text.ShouldContain(@"C:\ProgramData\CogiArtAuditus");
        text.ShouldContain("stays unless the owner chooses to remove the data");
        text.ShouldContain(@"C:\Program Files\CogiArtAuditus\scripts\Reset-AuditusOwner.ps1 -Reset");
        text.ShouldContain($"after {SetupCodeRules.MaxAgeDays} days");
        text.ShouldContain($"After {SetupCodeRules.MaxFailedAttempts} wrong codes the setup is blocked for {SetupCodeRules.BlockMinutes} minutes");
        text.ShouldContain($"({OwnerPasswordRules.MinLength} to {OwnerPasswordRules.MaxLength} characters)");
        text.ShouldContain("cannot be replaced by another one yet");
        text.ShouldContain("the setup installs it from Microsoft first");
        text.ShouldContain("preview build");
        text.ShouldContain("unknown publisher");
        text.ShouldContain("It asks whether to remove the data too (default: No)");
        text.ShouldContain("\"Open Auditus\", ticked");
        text.ShouldContain("a standard user who typed an administrator's password: the administrator account");
        text.ShouldNotContain("sudo");
        text.ShouldNotContain("Klacksy");
    }
}
