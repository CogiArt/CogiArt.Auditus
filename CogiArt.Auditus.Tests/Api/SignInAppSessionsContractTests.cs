// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>The sessions Auditus gives the shared sign-in keep the library's contract, on the real database.</summary>
[TestFixture]
[NonParallelizable]
public class SignInAppSessionsContractTests
{
    private AuditusApiFactory _factory = null!;
    private string _marker = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _marker = Path.GetTempFileName();
        _factory = new AuditusApiFactory();
        (await _factory.CreateSignedInClientAsync()).Dispose();
        await TestDatabase.EndSessionsAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory.Dispose();
        File.Delete(_marker);
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_contract_of_the_library_holds(bool asksForTheOwnDoor)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var harness = new SignInAppSessionsHarness(_factory, scope, _marker, asksForTheOwnDoor);

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(harness, DateTime.UtcNow));
    }
}
