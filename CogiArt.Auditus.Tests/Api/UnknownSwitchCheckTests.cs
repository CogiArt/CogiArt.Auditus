// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Architecture;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// A switch this version does not know ends the process instead of starting a second server; what the unit, the scripts, the tests and
/// ASP.NET pass as configuration goes through.
/// </summary>
[TestFixture]
public class UnknownSwitchCheckTests
{
    [TestCase("--pair-offers Ratio", "--pair-offers")]
    [TestCase("--app-token issue", "--app-token")]
    [TestCase("--urls http://127.0.0.1:5080 --reset-owner", "--reset-owner")]
    [TestCase("--urls=http://127.0.0.1:5080 --way-back=1", "--way-back")]
    [TestCase("--confirm", "--confirm")]
    [TestCase("--cleanup now", "--cleanup")]
    [TestCase("--environment --setup-link", "--setup-link")]
    [TestCase("--", "--")]
    public void An_unknown_switch_is_found(string arguments, string expected) =>
        UnknownSwitchCheck.Find(arguments.Split(' ')).ShouldBe(expected);

    [TestCase("--Logging:LogLevel:Microsoft.EntityFrameworkCore=Warning")]
    [TestCase("--Logging:LogLevel:Default Warning")]
    [TestCase("--urls=http://127.0.0.1:5080 --contentRoot=C:/x-y --Auditus:Speech:LocalSttUrl=http://127.0.0.1:9/ --Security:KeyRingPath=/a--b")]
    [TestCase("--urls http://127.0.0.1:5080 --environment Production --contentRoot /srv --applicationName CogiArt.Auditus.Api")]
    [TestCase("--ENVIRONMENT=Testing --AllowedHosts=* --HTTP_PORTS=8080 --TEST_CONTENTROOT_COGIART_AUDITUS_API=/srv")]
    [TestCase("--Auditus:Some-Name=1")]
    [TestCase("urls=http://127.0.0.1:5080")]
    public void Configuration_goes_through(string arguments) => UnknownSwitchCheck.Find(arguments.Split(' ')).ShouldBeNull();

    // These have arguments of their own, which the program takes out before it asks this check.
    [Test]
    public void The_program_takes_its_commands_out_before_it_looks_for_an_unknown_switch()
    {
        var program = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "CogiArt.Auditus.Api", "Program.cs"));
        var check = program.IndexOf("UnknownSwitchCheck.Find(", StringComparison.Ordinal);

        program.IndexOf("KcPairingCommandLine.IsRequested(args)", StringComparison.Ordinal).ShouldBeInRange(0, check);
        program.IndexOf("AuditusEmergencyLinkCommandLine.IsRequested(args)", StringComparison.Ordinal).ShouldBeInRange(0, check);
        program.IndexOf("KcAppTokenCommandLine.IsRequested(args)", StringComparison.Ordinal).ShouldBeInRange(0, check);
    }

    [Test]
    public void No_arguments_go_through() => UnknownSwitchCheck.Find([]).ShouldBeNull();

    [Test]
    public async Task The_message_names_the_switch_and_never_its_value()
    {
        var entry = typeof(UnknownSwitchCheck).Assembly.EntryPoint.ShouldNotBeNull();
        await using var error = new StringWriter();
        var before = Console.Error;
        Console.SetError(error);
        try
        {
            var result = entry.Invoke(null, [new[] { "--not-a-switch=a-secret-value" }]);

            (result is Task<int> task ? await task : result).ShouldBe(UnknownSwitchCheck.WrongCallExitCode);
        }
        finally
        {
            Console.SetError(before);
        }

        error.ToString().ShouldContain("--not-a-switch");
        error.ToString().ShouldNotContain("a-secret-value");
    }
}
