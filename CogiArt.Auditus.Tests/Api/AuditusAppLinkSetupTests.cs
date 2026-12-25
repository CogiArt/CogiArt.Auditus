// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Auditus.Api.Presentation.Hosting;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The address the AppLink source puts into a link code, per kind of installation: always one the library accepts (otherwise the host
/// would not start), and a placeholder where no linked app could reach Auditus (no code is created there, see the reader's tests).
/// </summary>
[TestFixture]
public class AuditusAppLinkSetupTests
{
    private const string PublicOrigin = "https://auditus.example.org";
    private const string Placeholder = "http://localhost/";

    [TestCase("http://127.0.0.1:5080", "http://127.0.0.1:5080/")]
    [TestCase("http://localhost:5080", "http://localhost:5080/")]
    [TestCase("http://[::1]:5080", "http://[::1]:5080/")]
    [TestCase("http://unix:/run/auditus/api.sock", Placeholder)]
    [TestCase("http://0.0.0.0:5080", Placeholder)]
    public void The_local_mode_names_the_loopback_address_it_listens_on(string urls, string expected) =>
        SourceAddressOf(new Dictionary<string, string?> { ["urls"] = urls }).ShouldBe(expected);

    [Test]
    public void The_internet_mode_names_the_public_origin() =>
        SourceAddressOf(new Dictionary<string, string?>
        {
            ["urls"] = "http://unix:/run/auditus/api.sock",
            ["Auditus:Deployment:Mode"] = "Internet",
            ["Auditus:Deployment:PublicOrigin"] = PublicOrigin,
        }).ShouldBe(PublicOrigin + "/");

    [TestCase("http://127.0.0.1:5080", "http://127.0.0.1:5080")]
    [TestCase("http://localhost:5080", null)]
    [TestCase("http://unix:/run/auditus/api.sock", null)]
    public void The_local_mode_returns_from_the_other_app_to_its_canonical_address(string urls, string? expected)
    {
        var options = new KcAppLinkOptions();
        AuditusAppLinkSetup.Apply(options, new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = urls }).Build());

        options.ReturnOrigin.ShouldBe(expected);
    }

    private static string SourceAddressOf(Dictionary<string, string?> settings)
    {
        var options = new KcAppLinkOptions();
        AuditusAppLinkSetup.Apply(options, new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

        options.SourceEnabled.ShouldBeTrue();
        options.SignInOnlyEnabled.ShouldBeTrue();
        options.LinkedEnabled.ShouldBeFalse();
        return AppLinkAddressRule.Normalize(options.SourceAddress).ShouldNotBeNull();
    }
}
