// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using Shouldly;

namespace CogiArt.Auditus.Tests.ChannelPlugins;

/// <summary>
/// The forms of a secret the echo check recognises: case-insensitive, an all-digit secret written as a JSON number in any form,
/// and up to three rounds of percent-encoding. Fragments stay unrecognisable by design.
/// </summary>
[TestFixture]
public class PluginSecretEchoTests
{
    private const string Secret = "ghp_AbCdEf1234567890";
    private const string Digits = "12345678901";

    private static bool Echoes(string secret, string json)
    {
        var manifest = new PluginPackageReader(null, new PluginScriptShape()).Read(PluginZip.Valid()).Package!.Manifest;
        var echo = PluginSecretEcho.Of(
            manifest, new Dictionary<string, string>(), new PluginSecretValues(new Dictionary<string, string> { ["token"] = secret }));
        using var document = JsonDocument.Parse(json);
        return echo.IsIn(json, document);
    }

    private static string Percent(string text) => string.Concat(Encoding.UTF8.GetBytes(text).Select(b => "%" + b.ToString("X2")));

    [Test]
    public void An_echo_in_another_case_is_recognised()
    {
        Echoes(Secret, "{\"a\":\"" + Secret.ToUpperInvariant() + "\"}").ShouldBeTrue();
    }

    [TestCase("{\"a\":1.2345678901e10}")]
    [TestCase("{\"a\":12345678901.0}")]
    [TestCase("{\"a\":[123456789010e-1]}")]
    public void An_all_digit_secret_written_as_a_number_is_recognised(string json)
    {
        Echoes(Digits, json).ShouldBeTrue();
    }

    [TestCase(2)]
    [TestCase(3)]
    public void A_secret_percent_encoded_several_times_is_recognised(int rounds)
    {
        var encoded = Secret;
        for (var round = 0; round < rounds; round++)
        {
            encoded = Percent(encoded);
        }

        Echoes(Secret, "{\"a\":\"" + encoded + "\"}").ShouldBeTrue();
    }

    [Test]
    public void A_split_secret_is_not_recognised()
    {
        Echoes(Secret, "{\"a\":\"" + Secret[..10] + "\",\"b\":\"" + Secret[10..] + "\"}").ShouldBeFalse();
    }
}
