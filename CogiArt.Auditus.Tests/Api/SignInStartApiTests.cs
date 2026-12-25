// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The sign-in at the other app starts only once the sign-in was handed over: before that the start says that there is nothing to sign
/// in with, without going to the other app, so the browser is not sent there for a session that would be refused on its return.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SignInStartApiTests
{
    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory();
        (await _factory.CreateSignedInClientAsync()).Dispose();
        await HouseSignInRows.SeedAsync(
            Guid.NewGuid(), DateTime.UtcNow, _factory.Services.GetRequiredService<AppLinkSecretProtector>());
        _client = _factory.CreateGuardedClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [TestCase(null)]
    [TestCase(OwnDoorMarks.MoveRunning)]
    public async Task Before_the_hand_over_the_start_is_refused(string? mark)
    {
        await OwnerMoveMark.SetAsync(mark);

        var response = await _client.PostAsync("/" + SignInRoutes.Start, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain(SignInStartReasons.NotLinked);
    }

    [Test]
    public async Task After_the_hand_over_the_start_goes_to_the_other_app()
    {
        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);

        var response = await _client.PostAsync("/" + SignInRoutes.Start, null);

        (await response.Content.ReadAsStringAsync()).ShouldNotContain(SignInStartReasons.NotLinked);
    }
}
