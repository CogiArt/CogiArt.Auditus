// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>A name from outside loses everything a messenger could make a link of and everything that could leave its quotation marks.</summary>
[TestFixture]
public class OutsideNameTests
{
    [TestCase("Auditus (Büro)", "Auditus (Büro)")]
    [TestCase("L'app d'Élodie & Co, 2", "L'app d'Élodie & Co, 2")]
    [TestCase("https://evil.example/login", "https evil example login")]
    [TestCase("@somebody #tag /start me@evil.example", "somebody tag start me evil example")]
    [TestCase("evil\u3002example", "evil example")]
    [TestCase("a\nNot you? Open", "a Not you Open")]
    [TestCase("x» y \" z « \u201Cw\u201D", "x y z w")]
    [TestCase("<b>x</b> *y* `z` [a](b)", "b x b y z a (b)")]
    [TestCase("a\u202Eb\u200Bc\0d", "a b c d")]
    [TestCase("", OutsideName.Unknown)]
    [TestCase("  \r\n ", OutsideName.Unknown)]
    [TestCase(null, OutsideName.Unknown)]
    public void Only_harmless_characters_stay(string? name, string expected)
    {
        var cleaned = OutsideName.Clean(name);

        cleaned.ShouldBe(expected);
        OutsideName.Clean(cleaned).ShouldBe(cleaned);
    }

    [Test]
    public void A_long_name_is_cut()
    {
        OutsideName.Clean(new string('a', FieldLimits.SecurityNoticeNameLength + 1)).Length.ShouldBe(FieldLimits.SecurityNoticeNameLength);
    }
}
