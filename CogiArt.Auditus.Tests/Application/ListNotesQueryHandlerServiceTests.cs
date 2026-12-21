// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Handlers;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The note list names the service from the table at read time only for a Verified mail (the name is the service label); a forged
/// mail, an ordinary mail and a key the table no longer has get none (the warning note carries the name in its own fixed text).
/// A mailbox mail whose sender domain only claims a service, with no stored verdict, gets that service as the unconfirmed service
/// (key, name and fixed entry page from the table); a Verified, a Failed, a chat or a non-mailbox note never does.
/// </summary>
[TestFixture]
public class ListNotesQueryHandlerServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Verified, "GitHub")]
    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Failed, null)]
    [TestCase(KnownServices.LinkedInKey, ServiceAuthenticity.Verified, "LinkedIn")]
    [TestCase(KnownServices.RedditKey, ServiceAuthenticity.Failed, null)]
    [TestCase("retired", ServiceAuthenticity.Verified, null)]
    [TestCase(null, null, null)]
    public async Task The_service_name_comes_from_the_table(string? key, ServiceAuthenticity? authenticity, string? name)
    {
        var item = await ListOneAsync(key, authenticity, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceName.ShouldBe(name);
        item.ServiceKey.ShouldBe(key);
        item.ServiceAuthenticity.ShouldBe(authenticity);
    }

    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Verified, KnownServices.GitHubEntryUrl)]
    [TestCase(KnownServices.LinkedInKey, ServiceAuthenticity.Verified, KnownServices.LinkedInEntryUrl)]
    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Failed, null)]
    [TestCase(KnownServices.RedditKey, ServiceAuthenticity.Failed, null)]
    [TestCase("retired", ServiceAuthenticity.Verified, null)]
    [TestCase(KnownServices.GitHubKey, null, null)]
    [TestCase(null, null, null)]
    public async Task The_service_entry_url_comes_from_the_table_for_a_verified_mail_only(
        string? key, ServiceAuthenticity? authenticity, string? entryUrl)
    {
        var item = await ListOneAsync(key, authenticity, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceEntryUrl.ShouldBe(entryUrl);
    }

    [Test]
    public async Task A_verified_service_mail_keeps_the_link_to_the_mail_next_to_the_entry_url()
    {
        const string mailLink = "https://mail.google.com/mail/u/?authuser=x";
        var builder = Substitute.For<INoteLinkBuilder>();
        builder.Kind.Returns(SourceKind.Imap);
        builder.Link(Arg.Any<NoteLinkSource>()).Returns(NoteOpenLink.Direct(NoteOpenLinkKind.Search, mailLink));
        var note = Note(KnownServices.GitHubKey, ServiceAuthenticity.Verified);
        var sources = new Dictionary<Guid, NoteLinkSource> { [note.MessageRefId] = new(SourceKind.Imap, null, "7:42", null) };

        var item = await ListAsync(note, new NoteLinkResolver([builder]), sources);

        item.ServiceEntryUrl.ShouldBe(KnownServices.GitHubEntryUrl);
        item.OpenUrl.ShouldBe(mailLink);
        item.OpenLinkKind.ShouldBe(NoteOpenLinkKind.Search);
        item.OpenVia.ShouldBe(NoteOpenVia.Direct);
    }

    [Test]
    public async Task The_string_form_shows_neither_the_open_url_nor_the_entry_url()
    {
        var note = Note(KnownServices.GitHubKey, ServiceAuthenticity.Verified);
        var item = await ListAsync(note, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceEntryUrl.ShouldNotBeNull();
        item.ToString().ShouldNotContain(item.ServiceEntryUrl);
    }

    [TestCase("security@mail.instagram.com", KnownServices.InstagramKey, "Instagram", KnownServices.InstagramEntryUrl)]
    [TestCase("noreply@GitHub.com", KnownServices.GitHubKey, "GitHub", KnownServices.GitHubEntryUrl)]
    [TestCase("anna@example.org", null, null, null)]
    [TestCase("security@mail.instagram.com.evil.example", null, null, null)]
    [TestCase("", null, null, null)]
    public async Task An_unverifiable_mailbox_mail_names_the_service_its_sender_domain_claims(
        string sender, string? key, string? name, string? entryUrl)
    {
        var item = await ListAsync(MailboxNote(sender, null, null), new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.UnconfirmedServiceKey.ShouldBe(key);
        item.UnconfirmedServiceName.ShouldBe(name);
        item.UnconfirmedServiceEntryUrl.ShouldBe(entryUrl);
        item.ServiceName.ShouldBeNull();
        item.ServiceEntryUrl.ShouldBeNull();
        item.ServiceKey.ShouldBeNull();
    }

    [TestCase(KnownServices.InstagramKey, ServiceAuthenticity.Failed)]
    [TestCase(KnownServices.InstagramKey, ServiceAuthenticity.Verified)]
    public async Task A_verified_or_forged_mail_gets_no_unconfirmed_service(string key, ServiceAuthenticity authenticity)
    {
        var note = MailboxNote("security@mail.instagram.com", key, authenticity);

        var item = await ListAsync(note, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.UnconfirmedServiceKey.ShouldBeNull();
        item.UnconfirmedServiceName.ShouldBeNull();
        item.UnconfirmedServiceEntryUrl.ShouldBeNull();
    }

    [Test]
    public async Task A_note_that_is_not_from_a_mailbox_gets_no_unconfirmed_service()
    {
        var note = MailboxNote("security@mail.instagram.com", null, null) with { FromMailbox = false };

        var item = await ListAsync(note, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.UnconfirmedServiceEntryUrl.ShouldBeNull();
    }

    [Test]
    public async Task A_chat_note_gets_no_unconfirmed_service()
    {
        var note = MailboxNote("security@mail.instagram.com", null, null) with { ChatContext = ChatContext.DirectMessage };

        var item = await ListAsync(note, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.UnconfirmedServiceEntryUrl.ShouldBeNull();
    }

    [Test]
    public async Task The_string_form_names_the_unconfirmed_service_but_not_its_entry_url()
    {
        var item = await ListAsync(
            MailboxNote("security@mail.instagram.com", null, null), new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.UnconfirmedServiceEntryUrl.ShouldNotBeNull();
        item.ToString().ShouldContain(KnownServices.InstagramKey);
        item.ToString().ShouldNotContain(item.UnconfirmedServiceEntryUrl);
    }

    [TestCase("security@facebookmail.com", KnownServices.FacebookKey, KnownServices.FacebookSecurityUrl)]
    [TestCase(" Security@FacebookMail.com ", KnownServices.FacebookKey, KnownServices.FacebookSecurityUrl)]
    [TestCase("noreply@account.meta.com", KnownServices.MetaKey, KnownServices.MetaEntryUrl)]
    public async Task A_verified_mail_of_a_confirmed_security_sender_opens_the_security_page(string sender, string key, string securityUrl)
    {
        var item = await ListAsync(MailboxNote(sender, key, ServiceAuthenticity.Verified), new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceEntryUrl.ShouldBe(securityUrl);
        item.ServiceEntryIsSecurityPage.ShouldBeTrue();
    }

    [TestCase("notification@facebookmail.com", KnownServices.FacebookKey, KnownServices.FacebookEntryUrl)]
    [TestCase("security@facebookmail.com.evil.example", KnownServices.FacebookKey, KnownServices.FacebookEntryUrl)]
    [TestCase("security@mail.instagram.com", KnownServices.InstagramKey, KnownServices.InstagramEntryUrl)]
    [TestCase("notifications@github.com", KnownServices.GitHubKey, KnownServices.GitHubEntryUrl)]
    [TestCase("security-noreply@linkedin.com", KnownServices.LinkedInKey, KnownServices.LinkedInEntryUrl)]
    public async Task Any_other_verified_sender_opens_the_entry_page(string sender, string key, string entryUrl)
    {
        var item = await ListAsync(MailboxNote(sender, key, ServiceAuthenticity.Verified), new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceEntryUrl.ShouldBe(entryUrl);
        item.ServiceEntryIsSecurityPage.ShouldBeFalse();
    }

    [TestCase(ServiceAuthenticity.Failed)]
    [TestCase(null)]
    public async Task A_security_sender_without_a_verified_verdict_never_gets_the_security_page(ServiceAuthenticity? authenticity)
    {
        var key = authenticity is null ? null : KnownServices.FacebookKey;
        var item = await ListAsync(
            MailboxNote(KnownServices.FacebookSecuritySender, key, authenticity), new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceEntryUrl.ShouldBeNull();
        item.ServiceEntryIsSecurityPage.ShouldBeFalse();
        item.UnconfirmedServiceEntryUrl.ShouldBe(authenticity is null ? KnownServices.FacebookEntryUrl : null);
    }

    private static Task<NoteListItem> ListOneAsync(
        string? key, ServiceAuthenticity? authenticity, NoteLinkResolver resolver, Dictionary<Guid, NoteLinkSource> sources) =>
        ListAsync(Note(key, authenticity), resolver, sources);

    private static async Task<NoteListItem> ListAsync(
        NoteListItem note, NoteLinkResolver resolver, Dictionary<Guid, NoteLinkSource> sources)
    {
        var repository = Substitute.For<IMessageRepository>();
        repository.ListNotesAsync(Arg.Any<NoteListFilter>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>())
            .Returns(new PagedList<NoteListItem>([note], 1, 1, 1));
        repository.ListLinkSourcesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>())
            .Returns(sources);
        var handler = new ListNotesQueryHandler(
            repository, resolver, TimeProvider.System, Options.Create(new AuditusOptions { NotePurgeEnabled = false }));

        var page = await handler.Handle(new ListNotesQuery(new NoteListFilter()), CancellationToken.None);

        return page.Items.Single();
    }

    private static NoteListItem Note(string? key, ServiceAuthenticity? authenticity) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Mail", MessagePlatform.Mail, "Sender", "sender@example.org", "Subject", Now, "Topic", "Gist",
        null, null, 3, NoteKind.Notification, "Reason", NoteGistKind.Summary, ServiceKey: key, ServiceAuthenticity: authenticity);

    private static NoteListItem MailboxNote(string sender, string? key, ServiceAuthenticity? authenticity) =>
        Note(key, authenticity) with { SenderAddress = sender, FromMailbox = true };
}
