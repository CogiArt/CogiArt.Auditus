// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Api.Presentation.Hosting;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The host of the move commands registers its services one by one and validates nothing ahead, so a missing one would show only when a
/// command runs.
/// </summary>
[TestFixture]
public class OwnerMoveHostGuardTests
{
    private const string BuildHostMethod = "BuildHost";

    private string _keyRing = null!;

    [SetUp]
    public void SetUp() => _keyRing = Path.Combine(Path.GetTempPath(), $"auditus-move-host-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_keyRing))
        {
            Directory.Delete(_keyRing, recursive: true);
        }
    }

    [Test]
    public async Task The_host_that_asks_the_other_app_builds_the_check_of_the_hand_over()
    {
        string[] settings = [TestDatabase.ConnectionArgument, $"--{DataProtectionSetup.KeyRingPathKey}={_keyRing}"];
        var build = typeof(OwnerMoveCommandLine).GetMethod(BuildHostMethod, BindingFlags.NonPublic | BindingFlags.Static).ShouldNotBeNull();

        await using var app = (WebApplication)build.Invoke(null, [settings, true, true])!;
        await using var scope = app.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<SignInHandOverCheck>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<ISignInAppSessions>().AcceptsEmergencyLink.ShouldBeTrue();
    }
}
