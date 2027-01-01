// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Assistant.Greeting;
using CogiArt.Auditus.Api.Application.Assistant.Setup;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Application.SetupPlaybooks;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Exceptions;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Providers;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The way out and the way back of one message: what the model gets, what is put back and what happens to a code that nobody gave out.
/// All names are invented.
/// </summary>
[TestFixture]
public class PromptMaskTests
{
    private const int Limit = 200;
    private const int AccountCounts = 120;
    private const int TimeSteps = 400;
    private const int MinutesPerStep = 1321;

    private static readonly string[] NoteLanguages = ["de", "en", "fr", "it"];

    private PromptMask _mask = null!;

    [SetUp]
    public void SetUp() => _mask = PromptMask.Of(PseudonymDictionary.Build(["Anna Meier"], [], []));

    [TestCase("NAME-0001", "Anna Meier")]
    [TestCase("NAME-0001s Offerte", "Anna Meiers Offerte")]
    [TestCase("NAME-0001-1 fragt", "Anna fragt")]
    [TestCase("Name-0001 fragt", "Anna Meier fragt")]
    [TestCase("NAME\u20110001 fragt", "Anna Meier fragt")]
    [TestCase("NAME_0001 fragt", "Anna Meier fragt")]
    public void A_code_becomes_its_value_again_in_every_spelling(string answer, string expected)
    {
        _mask.Body("Anna Meier", Limit, true).ShouldBe("NAME-0001");

        Restore(answer, 0).ShouldBe(expected);
    }

    [TestCase("NAME-0009 fragt")]
    [TestCase("NAME-1234 fragt")]
    [TestCase("Name-0009 fragt")]
    [TestCase("ADDR-0001 fragt")]
    public void A_code_nobody_gave_out_is_counted_and_never_kept(string answer)
    {
        _mask.Body("Anna Meier", Limit, true);

        Restore(answer, 1).ShouldBe(PromptMask.WithheldValue + " fragt");
    }

    [TestCase("NAME-001 fragt")]
    [TestCase("NAME-1 fragt")]
    [TestCase("name-001 fragt")]
    [TestCase("MAIL_001 fragt")]
    public void A_shortened_code_is_treated_like_one_nobody_gave_out(string answer)
    {
        _mask.Body("Anna Meier", Limit, true);

        Restore(answer, 1).ShouldBe(PromptMask.WithheldValue + " fragt");
    }

    [TestCase("Siehe REF-123 und NAME-001")]
    [TestCase("Siehe REF-2026-1 und REF-12-3")]
    [TestCase("Das Meier-Projekt, Anna-Meier und Meier-5")]
    public void A_text_of_the_message_with_a_hyphen_comes_back_as_it_stood(string text) =>
        Restore(_mask.Body(text, Limit, true), 0).ShouldBe(text);

    [TestCase("AHV 2027")]
    [TestCase("Ref 2026")]
    [TestCase("Tel 0441")]
    [TestCase("Tel 044")]
    [TestCase("Ref-12")]
    [TestCase("AHV 1")]
    public void Ordinary_words_in_front_of_a_number_are_no_codes(string answer) => Restore(answer, 0).ShouldBe(answer);

    [Test]
    public void A_text_of_the_message_that_looks_like_a_code_comes_back_as_it_stood()
    {
        var sent = _mask.Body("Anna Meier, siehe NAME-0001 und REF-2026", Limit, true);

        sent.ShouldStartWith("NAME-0001, siehe ");
        sent.ShouldNotContain("siehe NAME-0001");
        Restore(sent, 0).ShouldBe("Anna Meier, siehe NAME-0001 und REF-2026");
    }

    [Test]
    public void A_name_with_a_hidden_character_or_a_special_space_is_masked()
    {
        _mask.Body("An\u200Bna\u00A0Meier, An\u00ADna Meier", Limit, true).ShouldNotContain("eier");
    }

    [Test]
    public void A_value_the_limit_cuts_in_two_is_left_out()
    {
        const string start = "Schreib an ";

        _mask.Body(start + "anna@example.org bitte", start.Length + 6, true).ShouldBe(start);
        _mask.Body(start + "Anna Meier bitte", start.Length + 6, true).ShouldBe(start);
    }

    [Test]
    public void A_sender_is_masked_as_a_whole_an_empty_one_stays_empty_and_a_known_service_stays_readable()
    {
        _mask.Identity("Praxis am See", Limit).ShouldBe("NAME-0001");
        _mask.Identity("   ", Limit).Trim().ShouldBeEmpty();
        _mask.Identity(KnownServices.All[0].DisplayName, Limit).ShouldBe(KnownServices.All[0].DisplayName);
    }

    [Test]
    public void Without_masking_everything_stays_and_nothing_is_refused()
    {
        var request = new LLMProviderRequest { SystemPrompt = "S", Message = "anna@example.org" };

        PromptMask.None.Body("Anna Meier, anna@example.org", Limit, true).ShouldBe("Anna Meier, anna@example.org");
        PromptMask.None.SystemText("S").ShouldBe("S");
        PromptMask.None.Checked(request).ShouldBeSameAs(request);
        var withheld = 0;
        PromptMask.None.Restore("NAME-0009", ref withheld).ShouldBe("NAME-0009");
        withheld.ShouldBe(0);
    }

    [Test]
    public void A_request_with_a_value_left_in_either_text_is_refused_without_naming_it()
    {
        foreach (var request in new[]
        {
            new LLMProviderRequest { SystemPrompt = "Note for anna@example.org", Message = "M" },
            new LLMProviderRequest { SystemPrompt = "S", Message = "Hauptstrasse 5" },
        })
        {
            Should.Throw<PseudonymRefusedException>(() => _mask.Checked(request)).Message.ShouldBe(PseudonymDefaults.UnmaskedValueRefusedError);
        }
    }

    [Test]
    public void No_fixed_system_text_is_ever_taken_for_a_personal_value()
    {
        var texts = NoteLanguages
            .SelectMany(language => new[] { true, false }.SelectMany(briefing => new[]
            {
                DistillerPrompt.SystemText(language, briefing), ChatDistillerPrompt.SystemText(language, briefing),
            }))
            .Append(BulkRelevancePrompt.SystemText).Append(PromptMask.Explanation).Append(AssistantSystemPrompt.Text).Append(StartGreetingPrompt.SystemText);

        foreach (var text in texts)
        {
            PseudonymPatterns.HoldsPersonalValue(text).ShouldBeFalse(text);
        }
    }

    [Test]
    public void No_line_with_the_time_is_ever_taken_for_a_personal_value()
    {
        var start = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified);
        foreach (var zone in TimeZoneInfo.GetSystemTimeZones().Select(zone => zone.BaseUtcOffset).Distinct())
        {
            for (var step = 0; step < TimeSteps; step++)
            {
                var now = new DateTimeOffset(start.AddMinutes(step * MinutesPerStep), zone);
                var line = AssistantPromptBuilder.Build("m", now, [], "M", [], _ => { }).VolatileSystemPrompt;

                PseudonymPatterns.HoldsPersonalValue(line).ShouldBeFalse(line);
            }
        }
    }

    [Test]
    public void No_brief_of_a_setup_help_turn_is_ever_taken_for_a_personal_value()
    {
        foreach (var playbook in new SetupPlaybookCatalogue().All)
        {
            foreach (var step in playbook.StepsShown(true))
            {
                var brief = SetupHelpBrief.Build(
                    playbook.Kind, playbook.Key, step.Id, SetupFallbackReason.MissingExplanation, SetupErrorUniverse.All);

                PseudonymPatterns.HoldsPersonalValue(brief).ShouldBeFalse(brief);
            }
        }
    }

    [Test]
    public void No_line_about_the_channel_setup_is_ever_taken_for_a_personal_value()
    {
        var chosen = new DateTime(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);
        var kinds = Enum.GetValues<SourceKind>();
        foreach (var state in Enum.GetValues<ChannelSetupState>())
        {
            foreach (var skipped in new[] { true, false })
            {
                var guide = new ChannelSetupGuide
                {
                    State = state,
                    AutoOpenedUtc = chosen,
                    Choices = [.. kinds.Select(kind => new ChannelSetupChoice { Kind = kind, ChosenUtc = chosen, Skipped = skipped })],
                };
                var lines = Enumerable.Range(0, AccountCounts)
                    .Select(count => AssistantSetupStateLine.Compose(guide, [.. kinds.Select(kind => new SourceKindStat(kind, count, chosen.AddDays(-1)))], null))
                    .Append(AssistantSetupStateLine.Compose(guide, [], null))
                    .OfType<string>()
                    .ToList();

                lines.ShouldNotBeEmpty();
                foreach (var line in lines)
                {
                    PseudonymPatterns.HoldsPersonalValue(line).ShouldBeFalse(line);
                }
            }
        }
    }

    [Test]
    public void A_masked_text_holds_nothing_that_would_be_masked_again()
    {
        const string body = "Anna Meier, Hauptstrasse 5, CH-8000 Zürich, anna@example.org, 044 555 01 23, https://example.org/a, CH93 0076 2011 6238 5295 7";
        var sent = _mask.Body(body, Limit, true);

        foreach (var value in new[] { "Meier", "Hauptstrasse", "8000", "example.org", "555", "0076" })
        {
            sent.ShouldNotContain(value);
        }

        PseudonymPatterns.Find(sent).ShouldBeEmpty();
        Restore(sent, 0).ShouldBe(body);
    }

    private string Restore(string answer, int expectedWithheld)
    {
        var withheld = 0;
        var restored = _mask.Restore(answer, ref withheld);
        withheld.ShouldBe(expectedWithheld);
        return restored;
    }
}
