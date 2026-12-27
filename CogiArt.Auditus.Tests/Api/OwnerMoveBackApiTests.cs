// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// After the sign-in was taken back no owner row is left, so in the internet mode the next start makes a new setup code and only the
/// one-time link from the server's terminal opens the setup: without the code, with a wrong one and with the code from before nobody
/// becomes the owner. The connection to the app that handled the sign-in is gone, so also a new owner is not signed in through it.
/// </summary>
[TestFixture]
public class OwnerMoveBackApiTests
{
    private const string PublicOrigin = "https://auditus.example.org";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string SetupPath = "/api/session/setup";
    private const string SetupCodePath = "/api/session/setup/code";
    private const string SetupAuthenticatorPath = "/api/session/setup/authenticator";
    private const string SetupPasskeyPath = "/api/session/setup/passkey/options";
    private const string LoginPath = "/api/session/login";
    private const string HouseSignInPath = "/api/app-link/sign-in/start";
    private const string Password = "move-back-api-password-9d3e";
    private const string OldCode = "AAAA-AAAA-AAAA-AAAA";

    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);

    private string _folder = null!;
    private string _codeFile = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-move-back-{Guid.NewGuid():N}");
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
        Directory.CreateDirectory(_folder);
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = string.Empty,
            CreatedUtc = Now,
            PasswordChangedUtc = Now,
            OwnDoorMark = OwnDoorMarks.AtHouse,
            MoveNumber = Guid.NewGuid(),
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task Only_the_one_time_code_of_the_next_start_opens_the_setup()
    {
        await File.WriteAllTextAsync(_codeFile, OldCode);
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(new SharedAiSelection
            {
                Id = SingleRowIds.SharedAiSelection,
                LinkId = Guid.NewGuid(),
                ProviderId = "shared-test",
                ProviderName = "Shared Test",
                BaseUrl = "https://provider.example.test/v1",
                RequiresApiKey = true,
                ProtectedApiKey = "protected",
                ModelId = "m",
                ModelName = "M",
                ApiModelId = "m-1",
                ChangedUtc = Now,
            });
            await context.SaveChangesAsync();
            (await new OwnerMove(context).TakeBackAsync(
                MoveMarker.Absent, () => SetupCodeFile.TryDelete(_codeFile), Now, CancellationToken.None)).ShouldBe(OwnerMoveBack.Done);
        }

        using var factory = new AuditusApiFactory(settings: InternetModeApiTests.InternetSettings(_codeFile, ProxyNetwork));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);

        (await client.PostAsJsonAsync(LoginPath, new { password = string.Empty })).IsSuccessStatusCode.ShouldBeFalse();
        (await client.PostAsJsonAsync(SetupPath, new { password = Password })).IsSuccessStatusCode.ShouldBeFalse();
        (await client.PostAsJsonAsync(SetupAuthenticatorPath, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.PostAsJsonAsync(SetupPasskeyPath, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.PostAsJsonAsync(SetupCodePath, new { setupCode = OldCode })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await using (var check = TestDatabase.CreateContext())
        {
            check.OwnerAccounts.ShouldBeEmpty();
            var choice = await check.Set<SharedAiSelection>().SingleAsync();
            (choice.Pause, choice.ProtectedApiKey).ShouldBe((SharedAiPause.NotPaired, null));
        }

        var code = (await File.ReadAllTextAsync(_codeFile)).Trim();
        code.ShouldNotBe(OldCode);
        (await InternetModeApiTests.SetupAsync(client, code)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task No_sign_in_through_the_other_app_starts_for_the_next_owner()
    {
        using var factory = new AuditusApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        await HouseSignInRows.SeedAsync(Guid.NewGuid(), DateTime.UtcNow, factory.Services.GetRequiredService<AppLinkSecretProtector>());
        await using var context = TestDatabase.CreateContext();
        await context.Set<AppLinkSource>().ExecuteUpdateAsync(
            setters => setters.SetProperty(source => source.SameServerLinkId, source => source.LinkId));
        (await RefusalAsync(client)).ShouldContain(SignInStartReasons.Unreachable);

        (await new OwnerMove(context).TakeBackAsync(
            MoveMarker.Absent, () => SetupCodeFile.TryDelete(_codeFile), Now, CancellationToken.None)).ShouldBe(OwnerMoveBack.Done);
        context.OwnerAccounts.Add(
            new OwnerAccount { Id = SingleRowIds.OwnerAccount, PasswordHash = "stored-hash", CreatedUtc = Now, PasswordChangedUtc = Now });
        await context.SaveChangesAsync();

        (await RefusalAsync(client)).ShouldContain(SignInStartReasons.NotLinked);
        (await context.OwnerSessions.CountAsync()).ShouldBe(0);
    }

    private static async Task<string> RefusalAsync(HttpClient client)
    {
        using var answer = await client.PostAsync(HouseSignInPath, null);
        answer.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        return await answer.Content.ReadAsStringAsync();
    }
}
