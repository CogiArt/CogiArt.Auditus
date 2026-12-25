// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The condition of the hand-over in the running application: this release opens a session with an emergency link, so it hangs on the
/// connection alone, and a house that is not connected on this server or does not answer confirms nothing.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SignInHandOverCheckApiTests
{
    private AuditusApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new AuditusApiFactory();
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task Without_a_connection_the_sign_in_is_not_handed_over()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        (await scope.ServiceProvider.GetRequiredService<SignInHandOverCheck>().CheckAsync(CancellationToken.None))
            .ShouldBe(SignInHandOverReadiness.HouseNotConfirmed);
    }

    [Test]
    public async Task Without_a_connection_no_house_confirms() => (await ConfirmsAsync()).ShouldBeFalse();

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_house_that_does_not_answer_confirms_nothing(bool connectedOnThisServer)
    {
        await HouseSignInRows.SeedAsync(
            Guid.NewGuid(), DateTime.UtcNow, _factory.Services.GetRequiredService<AppLinkSecretProtector>());
        if (connectedOnThisServer)
        {
            await using var context = TestDatabase.CreateContext();
            await context.Set<AppLinkSource>().ExecuteUpdateAsync(
                setters => setters.SetProperty(source => source.SameServerLinkId, source => source.LinkId));
        }

        (await ConfirmsAsync()).ShouldBeFalse();
    }

    private async Task<bool> ConfirmsAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPairedHouse>().ConfirmsAsync(CancellationToken.None);
    }
}
