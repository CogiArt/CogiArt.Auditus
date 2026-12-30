// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Root's pairing of this app with the one that handles the sign-in: under which name it introduces itself, that the pairing leaves the
/// own sign-in alone, and when it refuses, so that no standing connection is replaced without root ending it first.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AuditusHousePairingApiTests
{
    private AuditusApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory();
        (await _factory.CreateSignedInClientAsync()).Dispose();
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    // The house offers a code for one name and refuses an exchange under another one or under none.
    [Test]
    public void The_app_introduces_itself_as_auditus() =>
        Options.AppLink.AppName.ShouldBe("auditus");

    // The house is played by the library's own source side of this application: the offer under the name root types, and the exchange of
    // the request this app really sends.
    [Test]
    public async Task A_code_offered_for_auditus_accepts_the_request_of_this_app()
    {
        const string returnOrigin = "http://localhost:5090";
        var house = new ExchangeAtHouseHandler();
        using var factory = new AuditusApiFactory(
            services =>
            {
                services.PostConfigure<CogiArtCommonOptions>(options => options.AppLink.ReturnOrigin = returnOrigin);
                services.AddHttpClient(AppLinkHttpClientNames.SourceOfThisServer).ConfigurePrimaryHttpMessageHandler(() => house);
            },
            settings: new Dictionary<string, string?> { [WebHostDefaults.ServerUrlsKey] = "http://127.0.0.1:5080" });
        house.Services = factory.Services;
        await using var scope = factory.Services.CreateAsyncScope();
        var (offered, created) = await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
            .OfferPairingAsync("auditus", returnOrigin, CancellationToken.None);
        offered.ShouldBe(AppLinkPairingOfferOutcome.Created);

        await scope.ServiceProvider.GetRequiredService<AppLinkPairingService>().PairAsync(created!.Code, CancellationToken.None);

        house.Accepted.ShouldBe(true);
    }

    // The command line pairing hands its notice over like the running service: stored with its row, apart from the state of the database.
    [Test]
    public async Task The_pairing_command_stores_its_notice_and_the_row_of_it()
    {
        const string returnOrigin = "http://localhost:5090";
        var house = new ExchangeAtHouseHandler { AnswersWithGrant = true };
        using var factory = new AuditusApiFactory(
            services =>
            {
                services.PostConfigure<CogiArtCommonOptions>(options => options.AppLink.ReturnOrigin = returnOrigin);
                services.AddHttpClient(AppLinkHttpClientNames.SourceOfThisServer).ConfigurePrimaryHttpMessageHandler(() => house);
            },
            settings: new Dictionary<string, string?> { [WebHostDefaults.ServerUrlsKey] = "http://127.0.0.1:5080" });
        house.Services = factory.Services;
        await using var scope = factory.Services.CreateAsyncScope();
        var (_, created) = await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
            .OfferPairingAsync("auditus", returnOrigin, CancellationToken.None);
        await using var context = TestDatabase.CreateContext();
        var before = await context.SignInEvents.MaxAsync(row => row.OccurredUtc);
        using var error = new StringWriter();

        var exitCode = await LinkWithPipedCodeAsync(factory.Services, created!.Code, error);

        exitCode.ShouldBe(KcPairingCommandLine.SucceededExitCode, error.ToString());
        (await context.OwnerSecurityNotices.AsNoTracking().SingleAsync()).Kind.ShouldBe(OwnerSecurityNoticeKind.ConnectedToHouse);
        var row = await context.SignInEvents.AsNoTracking().SingleAsync(entry => entry.Kind == SignInEventKind.ConnectedToHouse);
        row.OccurredUtc.ShouldBeGreaterThan(before);
        (await context.ReadStateUtcAsync(row.OccurredUtc.AddMinutes(1), CancellationToken.None)).ShouldBe(before);
    }

    // With this the library's pairing neither writes the mark of the own door nor ends a session.
    [Test]
    public void A_pairing_leaves_the_own_sign_in_alone() =>
        (Options.Auth.Enabled && Options.Auth.SignInAtHouse).ShouldBeFalse();

    [Test]
    public async Task Nothing_is_paired_while_a_move_runs()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.MoveRunning);

        var (exitCode, error) = await RunAsync(KcPairingCommandLine.LinkSwitch);

        exitCode.ShouldBe(AuditusPairingCommandLine.RefusedExitCode);
        error.ShouldContain("move");
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.AtHouse)]
    public async Task A_standing_connection_is_not_replaced_until_root_forgets_it(string? mark)
    {
        await SeedAttestedLinkAsync();
        await OwnerMoveMark.SetAsync(mark);

        (await RunAsync(KcPairingCommandLine.LinkSwitch)).ExitCode.ShouldBe(AuditusPairingCommandLine.RefusedExitCode);
        (await AttestedAsync()).ShouldBeTrue();

        (await RunAsync(KcPairingCommandLine.ForgetSameServerSwitch)).ExitCode.ShouldBe(KcPairingCommandLine.SucceededExitCode);

        (await AttestedAsync()).ShouldBeFalse();
        (await RunAsync(KcPairingCommandLine.LinkSwitch)).ExitCode.ShouldNotBe(AuditusPairingCommandLine.RefusedExitCode);
    }

    // The command takes the code only from a piped input, which a test run does not have: the library's overload that is told so.
    private static Task<int> LinkWithPipedCodeAsync(IServiceProvider services, string code, TextWriter error)
    {
        var run = typeof(KcPairingCommandLine).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .Single(method => method.Name == nameof(KcPairingCommandLine.RunAsync));
        return (Task<int>)run.Invoke(
            null, [services, new[] { KcPairingCommandLine.LinkSwitch }, new StringReader(AppLinkPairingCodeLine.Write(code)), TextWriter.Null, error, true, false])!;
    }

    private CogiArtCommonOptions Options => _factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;

    private async Task<(int ExitCode, string Error)> RunAsync(string pairingSwitch)
    {
        using var error = new StringWriter();
        var exitCode = await AuditusPairingCommandLine.RunAsync(
            _factory.Services, [pairingSwitch], new StringReader("not a code"), TextWriter.Null, error);
        return (exitCode, error.ToString());
    }

    private async Task SeedAttestedLinkAsync()
    {
        await HouseSignInRows.SeedAsync(
            Guid.NewGuid(), DateTime.UtcNow, _factory.Services.GetRequiredService<AppLinkSecretProtector>());
        await using var context = TestDatabase.CreateContext();
        await context.Set<AppLinkSource>().ExecuteUpdateAsync(
            setters => setters.SetProperty(source => source.SameServerLinkId, source => source.LinkId));
    }

    private static async Task<bool> AttestedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
        return source.SameServerLinkId == source.LinkId;
    }
}
