// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The open link of a plugin note: the stored template with the message id and conversation id percent-encoded, on its fixed host or
/// the account's own host; a tampered template, a plugin without a link and a missing host give none. The keyed account id has the
/// stored shape and tells different triples apart.
/// </summary>
[TestFixture]
public sealed class PluginNoteLinkBuilderTests
{
    private readonly PluginNoteLinkBuilder _builder = new();

    [Test]
    public void A_fixed_host_template_gets_the_encoded_id() =>
        _builder.Build(Source("https://news.example.org/item?id={id}", null, "a b"))
            .ShouldBe("https://news.example.org/item?id=a%20b");

    [Test]
    public void A_host_field_template_opens_on_the_account_host_with_the_conversation() =>
        _builder.Build(Source("https://{server}/c/{conversation}/{id}", "server", "c7|42", "social.example.org"))
            .ShouldBe("https://social.example.org/c/c7/42");

    [TestCase("http://news.example.org/{id}", null)]
    [TestCase("https://{server}/{id}", null)]
    [TestCase("https://{server}/{id}", "server")]
    public void A_tampered_template_or_a_missing_host_gives_no_link(string template, string? hostField) =>
        _builder.Build(Source(template, hostField, "1")).ShouldBeNull();

    [Test]
    public void A_plugin_without_a_link_gives_none() => _builder.Link(Source(null, null, "1")).ShouldBeNull();

    [Test]
    public void The_keyed_id_has_the_stored_shape_and_separates_the_parts()
    {
        var key = PluginAccountKey.Of("hacker-news", "example.org", "u1");
        LinkedDeviceMessageId.IsKey(key).ShouldBeTrue();
        PluginAccountKey.Of("hacker-news", "example.or", "gu1").ShouldNotBe(key);
        PluginAccountKey.Of("hacker-news", "example.org", "u1").ShouldBe(key);
    }

    private static NoteLinkSource Source(string? template, string? hostField, string externalId, string? host = null) =>
        new(SourceKind.Plugin, null, externalId, null, MailHost: host, PluginOpenLink: template, PluginHostFieldKey: hostField);
}
