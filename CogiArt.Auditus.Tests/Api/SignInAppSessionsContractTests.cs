// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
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
    private const string ProxyNetwork = "172.30.0.0/24";

    private AuditusApiFactory? _factory;
    private string _marker = null!;
    private string _folder = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _marker = Path.GetTempFileName();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-sign-in-contract-{Guid.NewGuid():N}");
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory?.Dispose();
        _factory = null;
        File.Delete(_marker);
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }

        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_contract_of_the_library_holds(bool asksForTheOwnDoor)
    {
        _factory = new AuditusApiFactory();
        (await _factory.CreateSignedInClientAsync()).Dispose();
        await TestDatabase.EndSessionsAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var harness = new SignInAppSessionsHarness(_factory, scope, _marker, asksForTheOwnDoor);
        await harness.SetHouseMarksAsync(setting: false, row: true);

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(harness, DateTime.UtcNow));
    }

    [Test]
    public async Task The_contract_holds_in_the_internet_mode_where_the_passkey_stays_the_own_door()
    {
        var setupCodeFile = Path.Combine(_folder, SetupCodeRules.FileName);
        _factory = new AuditusApiFactory(settings: InternetModeApiTests.InternetSettings(setupCodeFile, ProxyNetwork));
        var owner = new InternetOwnerProof(_factory, setupCodeFile);
        await owner.StoreOwnerAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var harness = new SignInAppSessionsHarness(_factory, scope, _marker, hasOwnDoor: true, owner);
        await harness.SetHouseMarksAsync(setting: false, row: true);

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(harness, DateTime.UtcNow));
    }
}
