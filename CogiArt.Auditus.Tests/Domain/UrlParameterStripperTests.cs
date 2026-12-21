// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

/// <summary>
/// Web addresses in a mail text keep scheme, host and path; their query string and fragment are cut, so tracking and one-click
/// sign-in parameters never reach the model. Text without an address stays as it is.
/// </summary>
[TestFixture]
public class UrlParameterStripperTests
{
    [TestCase("Sign in: https://www.instagram.com/accounts/one_click_login/?uid=abc&token=SECRET123&nonce=n1",
        "Sign in: https://www.instagram.com/accounts/one_click_login/")]
    [TestCase("Track https://click.example.com/ls/click?upn=SECRET123 now", "Track https://click.example.com/ls/click now")]
    [TestCase("<https://example.org/reset?code=SECRET123>", "<https://example.org/reset>")]
    [TestCase("HTTPS://Example.org/Path?Token=SECRET123", "HTTPS://Example.org/Path")]
    [TestCase("http://example.org/a#access_token=SECRET123", "http://example.org/a")]
    [TestCase("https://example.org?utm_source=SECRET123", "https://example.org")]
    [TestCase("(see \"https://example.org/x?k=SECRET123\")", "(see \"https://example.org/x\")")]
    [TestCase("(see https://a.example/x?k=SECRET123)", "(see https://a.example/x)")]
    [TestCase("[link](https://a.example/y?k=SECRET123)", "[link](https://a.example/y)")]
    [TestCase("Visit www.example.org/login?token=SECRET123 today", "Visit www.example.org/login today")]
    [TestCase("one https://a.example/p?x=SECRET123 two http://b.example/q#SECRET123 three",
        "one https://a.example/p two http://b.example/q three")]
    public void Query_strings_and_fragments_are_cut_from_web_addresses(string text, string expected)
    {
        var stripped = UrlParameterStripper.Strip(text);

        stripped.ShouldBe(expected);
        stripped.ShouldNotContain("SECRET123");
    }

    [TestCase("Is this ok? Meet at #3, see https://example.org/path.", "Is this ok? Meet at #3, see https://example.org/path.")]
    [TestCase("mailto:anna@example.org?subject=Hi", "mailto:anna@example.org?subject=Hi")]
    [TestCase("", "")]
    public void Text_outside_web_addresses_is_kept(string text, string expected)
    {
        UrlParameterStripper.Strip(text).ShouldBe(expected);
    }

    [Test]
    public void Null_becomes_an_empty_text()
    {
        UrlParameterStripper.Strip(null).ShouldBe(string.Empty);
    }
}
