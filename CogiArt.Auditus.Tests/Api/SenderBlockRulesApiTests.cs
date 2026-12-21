// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The sender block routes on the real server: a rule is made from a mail note (the sender comes from the stored reference, in lower
/// case, the whole domain only when asked), listed with its hit counter, its subject phrase changed and removed; a chat note, a forged
/// sender and a twin rule are refused with the field key and nothing of the body or the sender repeated; a full list is a 409, an
/// unknown note or rule a 404, a body over the limit a 413; the routes need the session and a write the guard header. The note list
/// says which notes come from a mailbox. A rule can also be typed in (route by-sender): the sender is parsed strictly and stored in lower
/// case, the whole domain of a recognised service is refused. On both ways and on a changed phrase a rule that a broader rule covers is
/// refused and names that rule, and a broader rule takes over the narrower ones with their hits.
/// </summary>
[TestFixture]
public class SenderBlockRulesApiTests
{
    private const string RulesPath = "/api/sender-block-rules";
    private const string BySenderPath = "/api/sender-block-rules/by-sender";
    private const string NotesPath = "/api/notes";
    private const string ErrorsProperty = "errors";
    private const string Marker = "block-marker-4b7e";
    private const string JobsAddress = "Jobs-Listings@LinkedIn.com";

    private static readonly DateTime Now = DateTime.UtcNow;

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = AuditusApiFactory.StartOnKestrel();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_rule_made_from_a_mail_note_is_listed_changed_and_removed()
    {
        var note = await AddNoteAsync(SourceKind.Imap, JobsAddress);

        var response = await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, subjectPhrase = "  Job‮angebot " });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        answer.GetProperty("mergedCount").GetInt32().ShouldBe(0);
        var created = answer.GetProperty("rule");
        created.GetProperty("sender").GetString().ShouldBe("jobs-listings@linkedin.com");
        created.GetProperty("scope").GetString().ShouldBe("Address");
        created.GetProperty("channel").GetString().ShouldBe("Mail");
        created.GetProperty("subjectPhrase").GetString().ShouldBe("Jobangebot");
        created.GetProperty("hitCount").GetInt32().ShouldBe(0);
        var id = created.GetProperty("id").GetGuid();
        (await ListAsync()).Single().GetProperty("id").GetGuid().ShouldBe(id);

        var changed = await _client.PutAsJsonAsync($"{RulesPath}/{id}", new { subjectPhrase = "  " });
        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await changed.Content.ReadAsStringAsync()).RootElement.GetProperty("mergedCount").GetInt32().ShouldBe(0);
        (await ListAsync()).Single().GetProperty("subjectPhrase").ValueKind.ShouldBe(JsonValueKind.Null);

        (await _client.DeleteAsync($"{RulesPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_whole_domain_is_taken_only_when_asked()
    {
        var note = await AddNoteAsync(SourceKind.Imap, "Offers@Shop.Example.org");

        var response = await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, wholeDomain = true });

        var created = await RuleOfAsync(response);
        created.GetProperty("sender").GetString().ShouldBe("shop.example.org");
        created.GetProperty("scope").GetString().ShouldBe("Domain");
    }

    [Test]
    public async Task A_chat_note_a_forged_sender_an_address_without_domain_and_a_twin_rule_are_refused_without_repeating_anything()
    {
        await ShouldBeRefusedWithAsync(
            await PostAsync(await AddNoteAsync(SourceKind.Slack, $"{Marker}@example.org")), "MessageRefId");
        await ShouldBeRefusedWithAsync(
            await PostAsync(await AddNoteAsync(SourceKind.Imap, $"{Marker}@linkedin.com", ServiceAuthenticity.Failed)), "MessageRefId");
        await ShouldBeRefusedWithAsync(await PostAsync(await AddNoteAsync(SourceKind.Imap, Marker)), "MessageRefId");

        var note = await AddNoteAsync(SourceKind.Imap, $"{Marker}@example.org");
        (await PostAsync(note)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await ShouldBeRefusedWithAsync(await PostAsync(note), "SubjectPhrase");
        (await ListAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task The_whole_domain_of_a_recognised_service_is_refused_but_its_one_address_may_be_hidden()
    {
        var note = await AddNoteAsync(SourceKind.Imap, JobsAddress, ServiceAuthenticity.Verified);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, wholeDomain = true }), "WholeDomain");
        (await PostAsync(note)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_whole_domain_of_a_service_is_refused_also_for_a_mail_without_a_verdict_and_for_its_sub_domains()
    {
        var plain = await AddNoteAsync(SourceKind.Imap, "Jobs@LinkedIn.com", ServiceAuthenticity.None);
        var sub = await AddNoteAsync(SourceKind.Imap, "news@e.linkedin.com", ServiceAuthenticity.None);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(RulesPath, new { messageRefId = plain, wholeDomain = true }), "WholeDomain");
        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(RulesPath, new { messageRefId = sub, wholeDomain = true }), "WholeDomain");
        (await PostAsync(plain)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_too_long_subject_phrase_is_refused_with_the_field_key()
    {
        var note = await AddNoteAsync(SourceKind.Imap, JobsAddress);
        var phrase = Marker + new string('x', SenderBlockLimits.MaxSubjectPhraseLength);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, subjectPhrase = phrase }), "SubjectPhrase");
    }

    [Test]
    public async Task A_full_list_is_409_and_an_unknown_note_or_rule_404()
    {
        (await PostAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.PutAsJsonAsync($"{RulesPath}/{Guid.NewGuid()}", new { subjectPhrase = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync($"{RulesPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await using (var context = TestDatabase.CreateContext())
        {
            for (var index = 0; index < SenderBlockLimits.MaxRules; index++)
            {
                context.SenderBlockRules.Add(new SenderBlockRule
                {
                    Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Sender = $"sender{index}@example.org", CreatedUtc = Now,
                });
            }

            await context.SaveChangesAsync();
        }

        (await PostAsync(await AddNoteAsync(SourceKind.Imap, JobsAddress))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_body_over_the_limit_is_refused_with_413()
    {
        var body = $"{{\"subjectPhrase\":\"{new string('a', SecretRequestLimits.MaxBodyBytes)}\"}}";

        var response = await _client.PostAsync(RulesPath, new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task Without_a_session_the_list_is_401_and_without_the_guard_header_a_write_is_403()
    {
        using var anonymous = _factory.CreateGuardedClient();
        (await anonymous.GetAsync(RulesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        (await unguarded.PostAsJsonAsync(RulesPath, new { messageRefId = await AddNoteAsync(SourceKind.Imap, JobsAddress) }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_note_list_says_which_notes_come_from_a_mailbox()
    {
        var mail = await AddNoteAsync(SourceKind.Imap, JobsAddress);
        var chat = await AddNoteAsync(SourceKind.Slack, "someone@example.org");

        var items = JsonDocument.Parse(await _client.GetStringAsync($"{NotesPath}?state=All")).RootElement.GetProperty("items").EnumerateArray().ToList();

        items.Single(item => item.GetProperty("messageRefId").GetGuid() == mail).GetProperty("fromMailbox").GetBoolean().ShouldBeTrue();
        items.Single(item => item.GetProperty("messageRefId").GetGuid() == chat).GetProperty("fromMailbox").GetBoolean().ShouldBeFalse();
        items.Single(item => item.GetProperty("messageRefId").GetGuid() == mail).GetProperty("knownServiceDomain").GetBoolean().ShouldBeTrue();
        items.Single(item => item.GetProperty("messageRefId").GetGuid() == chat).GetProperty("knownServiceDomain").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_rule_typed_in_without_a_note_is_stored_in_lower_case_as_an_address_or_a_domain()
    {
        var address = await _client.PostAsJsonAsync(BySenderPath, new { sender = "  News@Shop.Example.ORG ", subjectPhrase = " Rabatt " });
        address.StatusCode.ShouldBe(HttpStatusCode.Created);
        var stored = await RuleOfAsync(address);
        stored.GetProperty("sender").GetString().ShouldBe("news@shop.example.org");
        stored.GetProperty("scope").GetString().ShouldBe("Address");
        stored.GetProperty("subjectPhrase").GetString().ShouldBe("Rabatt");

        var domain = await RuleOfAsync(await _client.PostAsJsonAsync(BySenderPath, new { sender = "Other.Example.net", wholeDomain = true }));
        domain.GetProperty("sender").GetString().ShouldBe("other.example.net");
        domain.GetProperty("scope").GetString().ShouldBe("Domain");

        var fromAddress = await RuleOfAsync(await _client.PostAsJsonAsync(BySenderPath, new { sender = "x@Third.example.com", wholeDomain = true }));
        fromAddress.GetProperty("sender").GetString().ShouldBe("third.example.com");
        (await ListAsync()).Count.ShouldBe(3);
    }

    [TestCase("")]
    [TestCase("block-marker-4b7e")]
    [TestCase("block-marker-4b7e@")]
    [TestCase("@block-marker-4b7e.org")]
    [TestCase("block-marker-4b7e@localhost")]
    [TestCase("block marker-4b7e@example.org")]
    [TestCase("block-marker-4b7e@@example.org")]
    [TestCase("a@block-marker-4b7e@example.org")]
    [TestCase(".block-marker-4b7e@example.org")]
    [TestCase("block..marker-4b7e@example.org")]
    [TestCase("block-marker-4b7e@example.org.")]
    [TestCase("block-marker-4b7e@-example.org")]
    [TestCase("block-marker-4b7e@exa_mple.org")]
    [TestCase("block-marker-4b7e@example..org")]
    [TestCase("<block-marker-4b7e@example.org>")]
    [TestCase(@"block-marker-4b7e@example.org\u0000")]
    [TestCase(@"block-marker-4b7e\u200b@example.org")]
    public async Task A_typed_in_sender_that_is_no_plausible_address_is_refused_with_the_sender_key(string sender)
    {
        var body = $"{{\"sender\":\"{sender}\"}}";

        await ShouldBeRefusedWithAsync(
            await _client.PostAsync(BySenderPath, new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json)), "Sender");
        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_typed_in_domain_that_is_no_host_name_and_a_too_long_sender_are_refused_with_the_sender_key()
    {
        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(BySenderPath, new { sender = "nodot", wholeDomain = true }), "Sender");
        await ShouldBeRefusedWithAsync(
            await _client.PostAsJsonAsync(BySenderPath, new { sender = $"{new string('a', SenderBlockLimits.MaxSenderLength)}.org", wholeDomain = true }),
            "Sender");
        await ShouldBeRefusedWithAsync(
            await _client.PostAsJsonAsync(BySenderPath, new { sender = $"{new string('a', SenderBlockLimits.MaxLocalPartLength + 1)}@example.org" }),
            "Sender");
        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_typed_in_whole_domain_of_a_recognised_service_is_refused_but_its_one_address_may_be_hidden()
    {
        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(BySenderPath, new { sender = "LinkedIn.com", wholeDomain = true }), "WholeDomain");
        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(BySenderPath, new { sender = "e.linkedin.com", wholeDomain = true }), "WholeDomain");
        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(BySenderPath, new { sender = JobsAddress, wholeDomain = true }), "WholeDomain");

        (await _client.PostAsJsonAsync(BySenderPath, new { sender = JobsAddress })).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_typed_in_twin_is_refused_with_the_subject_key()
    {
        (await _client.PostAsJsonAsync(BySenderPath, new { sender = "a@example.org", subjectPhrase = "News" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(BySenderPath, new { sender = "A@Example.org", subjectPhrase = "NEWS" }), "SubjectPhrase");
    }

    [Test]
    public async Task A_rule_a_broader_rule_covers_is_refused_on_both_ways_and_names_the_covering_rule()
    {
        (await _client.PostAsJsonAsync(BySenderPath, new { sender = JobsAddress })).StatusCode.ShouldBe(HttpStatusCode.Created);
        var note = await AddNoteAsync(SourceKind.Imap, JobsAddress);

        var fromNote = await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, subjectPhrase = "Ist unnötig" });
        var typed = await _client.PostAsJsonAsync(BySenderPath, new { sender = JobsAddress, subjectPhrase = "Ist unnötig" });

        foreach (var response in new[] { fromNote, typed })
        {
            var covering = await CoveringRuleOfAsync(response);
            covering.GetProperty("sender").GetString().ShouldBe("jobs-listings@linkedin.com");
            covering.GetProperty("subjectPhrase").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        (await ListAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_domain_rule_with_a_phrase_covers_an_address_of_that_domain_whose_phrase_contains_it_but_no_other_domain()
    {
        (await _client.PostAsJsonAsync(BySenderPath, new { sender = "example.org", wholeDomain = true, subjectPhrase = "Rabatt" }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        await CoveringRuleOfAsync(await _client.PostAsJsonAsync(BySenderPath, new { sender = "shop@Example.org", subjectPhrase = "Rabatt heute" }));
        (await _client.PostAsJsonAsync(BySenderPath, new { sender = "shop@example.org", subjectPhrase = "News" })).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await _client.PostAsJsonAsync(BySenderPath, new { sender = "shop@sub.example.org", subjectPhrase = "Rabatt" })).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await _client.PostAsJsonAsync(BySenderPath, new { sender = "shop@example.org" })).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_broader_rule_takes_over_the_narrower_rules_it_covers_with_their_hits()
    {
        var lastHit = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        await AddRuleAsync(SenderBlockScope.Address, "jobs@example.org", "Ist unnötig", 3, lastHit);
        await AddRuleAsync(SenderBlockScope.Address, "news@example.org", null, 4, lastHit.AddDays(1));
        await AddRuleAsync(SenderBlockScope.Address, "news@other.org", null, 5, lastHit.AddDays(2));

        var response = await _client.PostAsJsonAsync(BySenderPath, new { sender = "example.org", wholeDomain = true });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("mergedCount").GetInt32().ShouldBe(2);
        var rules = await ListAsync();
        rules.Count.ShouldBe(2);
        var domain = rules.Single(rule => rule.GetProperty("sender").GetString() == "example.org");
        domain.GetProperty("hitCount").GetInt32().ShouldBe(7);
        domain.GetProperty("lastHitUtc").GetDateTime().ToUniversalTime().ShouldBe(lastHit.AddDays(1));
    }

    [Test]
    public async Task A_note_rule_without_a_phrase_takes_over_the_same_address_with_a_phrase()
    {
        await AddRuleAsync(SenderBlockScope.Address, "jobs-listings@linkedin.com", "Ist unnötig", 2, Now);
        var note = await AddNoteAsync(SourceKind.Imap, JobsAddress);

        var response = await PostAsync(note);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("mergedCount").GetInt32().ShouldBe(1);
        (await ListAsync()).Single().GetProperty("hitCount").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task A_changed_phrase_that_another_rule_covers_is_refused_and_one_that_broadens_takes_over_the_narrower_rules()
    {
        await AddRuleAsync(SenderBlockScope.Address, "a@example.org", "Rabatt", 0, null);
        var broad = await AddRuleAsync(SenderBlockScope.Address, "a@example.org", "Rabatt heute", 1, Now);
        var other = await AddRuleAsync(SenderBlockScope.Address, "a@example.org", "News", 2, Now);

        await CoveringRuleOfAsync(await _client.PutAsJsonAsync($"{RulesPath}/{broad}", new { subjectPhrase = "Rabatt heute gratis" }));

        var changed = await _client.PutAsJsonAsync($"{RulesPath}/{other}", new { subjectPhrase = (string?)null });
        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await changed.Content.ReadAsStringAsync()).RootElement.GetProperty("mergedCount").GetInt32().ShouldBe(2);
        var rule = (await ListAsync()).Single();
        rule.GetProperty("id").GetGuid().ShouldBe(other);
        rule.GetProperty("hitCount").GetInt32().ShouldBe(3);
    }

    [Test]
    public async Task The_typed_in_route_needs_the_session_the_guard_header_and_a_small_body()
    {
        using var anonymous = _factory.CreateGuardedClient();
        (await anonymous.PostAsJsonAsync(BySenderPath, new { sender = "a@example.org" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        (await unguarded.PostAsJsonAsync(BySenderPath, new { sender = "a@example.org" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var body = $"{{\"sender\":\"{new string('a', SecretRequestLimits.MaxBodyBytes)}\"}}";
        (await _client.PostAsync(BySenderPath, new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json)))
            .StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await ListAsync()).ShouldBeEmpty();
    }

    private static async Task<JsonElement> RuleOfAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("rule");

    private static async Task<JsonElement> CoveringRuleOfAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        root.GetProperty(ErrorsProperty).EnumerateObject().Select(property => property.Name).ShouldContain("CoveredBy");
        return root.GetProperty("coveringRule");
    }

    private static async Task<Guid> AddRuleAsync(SenderBlockScope scope, string sender, string? phrase, int hits, DateTime? lastHitUtc)
    {
        var rule = new SenderBlockRule
        {
            Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Scope = scope, Sender = sender, SubjectPhrase = phrase, HitCount = hits,
            LastHitUtc = lastHitUtc, CreatedUtc = Now,
        };
        await using var context = TestDatabase.CreateContext();
        context.SenderBlockRules.Add(rule);
        await context.SaveChangesAsync();
        return rule.Id;
    }

    private Task<HttpResponseMessage> PostAsync(Guid messageRefId) => _client.PostAsJsonAsync(RulesPath, new { messageRefId });

    private async Task<List<JsonElement>> ListAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(RulesPath)).RootElement.EnumerateArray().ToList();

    private static async Task<Guid> AddNoteAsync(
        SourceKind kind, string senderAddress, ServiceAuthenticity authenticity = ServiceAuthenticity.None)
    {
        var chat = kind == SourceKind.Slack;
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = chat ? SourceAuthKind.SlackUserToken : SourceAuthKind.Password,
            DisplayName = "Source", Host = chat ? "example.slack.com" : "imap.example.org", Port = 993, UseSsl = true, UserName = "me",
            Folder = "INBOX", ProtectedSecret = "secret", IsEnabled = true, CreatedUtc = Now,
            ExternalTeamId = chat ? "T0TEAM01" : null, ExternalUserId = chat ? "U0SELF01" : null,
        };
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id,
            ExternalId = chat ? $"D0CONV01:1.{Random.Shared.Next(100000, 999999)}" : $"7:{Random.Shared.Next(1, int.MaxValue)}",
            Platform = chat ? MessagePlatform.Slack : MessagePlatform.Mail, ChatContext = chat ? ChatContext.DirectMessage : null,
            ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now, SenderAddress = senderAddress,
            ServiceKey = authenticity == ServiceAuthenticity.None ? null : KnownServices.LinkedInKey, ServiceAuthenticity = authenticity,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(messageRef);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = messageRef.Id, Topic = "T", Gist = "G", Importance = 3, Reason = "R", Language = "en",
            CreatedUtc = Now, ExpiresUtc = Now.AddDays(PipelineDefaults.NoteRetentionDays),
        });
        await context.SaveChangesAsync();
        return messageRef.Id;
    }

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(Marker);
        JsonDocument.Parse(text).RootElement.GetProperty(ErrorsProperty).EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }
}
