// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Controllers;
using CogiArt.Auditus.Tests.Infrastructure;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Every writing route of the session, over HTTP in the internet mode, while the own door is closed: each one refuses a request that
/// would otherwise be right, and nothing is counted, checked or stored. The routes are read from the application, so a new one fails
/// this test until it is listed here with its refusal or among those that ask for no password or code. With the door open, a derived
/// session gets the same refusals from the routes for the own credentials and from the step-up with password, even while it is fresh.
/// </summary>
[TestFixture]
public class OwnDoorApiTests
{
    private const string Password = "own-door-api-password-6b1d";
    private const string NewPassword = "own-door-api-password-2c7a";
    private const string PublicOrigin = "https://auditus.example.org";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string TotpSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const string SetupCode = "AAAA-AAAA-AAAA-AAAA";
    private const string LoginPath = "api/session/login";

    private static readonly DateTimeOffset Start = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    private static readonly string[] OwnCredentialRoutes =
    [
        "POST api/session/password", "POST api/session/totp/enrolment", "POST api/session/totp", "POST api/session/totp/disable",
        "POST api/session/recovery-codes", "POST api/session/step-up",
    ];

    private static readonly string[] AskNoPasswordOrCode =
    [
        "POST api/session/logout", "DELETE api/session/pending-changes", "DELETE api/session/pending-changes/notice",
    ];

    private string _folder = null!;
    private AdjustableTimeProvider _time = null!;
    private AuditusApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-own-door-{Guid.NewGuid():N}");
        _time = new AdjustableTimeProvider(Start);
        using (var local = new AuditusApiFactory())
        using (var setup = local.CreateGuardedClient())
        {
            (await setup.PostAsJsonAsync("/api/session/setup", new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await TestDatabase.ResetAsync();
        await SetAuthenticatorAsync("not-protected-yet");
        _factory = new AuditusApiFactory(
            services => services.AddSingleton<TimeProvider>(_time),
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork));
        await SetAuthenticatorAsync(_factory.Services.GetRequiredService<ISecretProtector>().Protect(TotpSecret));
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task Every_writing_session_route_refuses_and_changes_nothing()
    {
        using var client = await SignInAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE owner_account SET own_door_mark = 'a value of a later version'");
        }

        var refusals = Refusals(CurrentCode());
        WritingSessionRoutes().ShouldBe(refusals.Keys.Concat(AskNoPasswordOrCode), ignoreOrder: true);
        var before = await StateAsync();

        foreach (var (route, (body, expected)) in refusals)
        {
            var response = await client.PostAsJsonAsync(route.Split(' ')[1], body);

            response.StatusCode.ShouldBe(expected, route);
        }

        (await StateAsync()).ShouldBe(before);
    }

    [Test]
    public async Task A_derived_session_is_refused_by_every_route_for_the_own_credentials_and_changes_nothing()
    {
        using var client = await SignInAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            var signedIn = await context.OwnerSessions
                .Where(session => session.AuthMethod == OwnerAuthMethod.PasswordTotp).Select(session => session.Id).SingleAsync();
            await context.OwnerSessions.ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthMethod, OwnerAuthMethod.House));
            await HouseSignInRows.SeedAsync(signedIn, _time.GetUtcNow().UtcDateTime);
        }

        var refusals = Refusals(CurrentCode());
        var before = await StateAsync();

        foreach (var route in OwnCredentialRoutes)
        {
            var (body, expected) = refusals[route];
            var response = await client.PostAsJsonAsync(route.Split(' ')[1], body);

            response.StatusCode.ShouldBe(expected, route);
        }

        (await StateAsync()).ShouldBe(before);
    }

    private async Task<HttpClient> SignInAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        (await client.PostAsJsonAsync(LoginPath, new { password = Password, totpCode = CurrentCode() })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        return client;
    }

    private static Dictionary<string, (object Body, HttpStatusCode Status)> Refusals(string code) => new()
    {
        ["POST api/session/setup"] = (new { password = NewPassword }, HttpStatusCode.NotFound),
        ["POST api/session/setup/code"] = (new { setupCode = SetupCode }, HttpStatusCode.NotFound),
        ["POST api/session/setup/authenticator"] = (new { setupCode = SetupCode }, HttpStatusCode.NotFound),
        ["POST api/session/setup/passkey/options"] = (new { setupCode = SetupCode }, HttpStatusCode.NotFound),
        ["POST api/session/login"] = (new { password = Password, totpCode = code }, HttpStatusCode.Unauthorized),
        ["POST api/session/step-up"] = (new { password = Password, totpCode = code }, HttpStatusCode.Conflict),
        ["POST api/session/password"] = (new { currentPassword = Password, newPassword = NewPassword }, HttpStatusCode.UnprocessableEntity),
        ["POST api/session/totp/enrolment"] = (new { currentCode = code }, HttpStatusCode.Conflict),
        ["POST api/session/totp"] = (new { code }, HttpStatusCode.Conflict),
        ["POST api/session/totp/disable"] = (new { code }, HttpStatusCode.Conflict),
        ["POST api/session/recovery-codes"] = (new { currentCode = code }, HttpStatusCode.Conflict),
        ["POST api/session/pending-changes/cancel"] = (new { code }, HttpStatusCode.Conflict),
    };

    private List<string> WritingSessionRoutes() =>
        _factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Where(action => action.ControllerTypeInfo.AsType() == typeof(SessionController))
            .SelectMany(action => action.ActionConstraints!.OfType<HttpMethodActionConstraint>()
                .SelectMany(constraint => constraint.HttpMethods)
                .Where(method => method != HttpMethod.Get.Method)
                .Select(method => $"{method} {action.AttributeRouteInfo!.Template}"))
            .ToList();

    private static async Task SetAuthenticatorAsync(string protectedSecret)
    {
        await using var context = TestDatabase.CreateContext();
        await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters
            .SetProperty(owner => owner.ProtectedTotpSecret, protectedSecret)
            .SetProperty(owner => owner.TotpEnrolledUtc, DateTime.UtcNow)
            .SetProperty(owner => owner.TotpLastStep, (long?)null));
    }

    private static async Task<string> StateAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var owner = await context.OwnerAccounts.AsNoTracking().SingleAsync();
        var sessions = await context.OwnerSessions.AsNoTracking().OrderBy(session => session.Id).ToListAsync();
        return string.Join('|',
            owner.PasswordHash, owner.CredentialVersion, owner.ProtectedTotpSecret, owner.TotpLastStep,
            await context.OwnerRecoveryCodes.CountAsync(), await context.AuthThrottles.CountAsync(), await context.SignInEvents.CountAsync(),
            string.Join(',', sessions.Select(session => $"{session.Id}:{session.RevokedUtc}:{session.AuthenticatedUtc}")));
    }

    private string CurrentCode()
    {
        Base32.TryDecode(TotpSecret, out var secret).ShouldBeTrue();
        return Totp.Code(secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));
    }
}
