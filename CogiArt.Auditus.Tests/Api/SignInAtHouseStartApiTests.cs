// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>The real start of the application runs the check of the marker file.</summary>
[TestFixture]
public class SignInAtHouseStartApiTests
{
    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [Test]
    public void The_application_does_not_start_with_the_marker_file_and_no_marked_owner()
    {
        var marker = Path.GetTempFileName();
        try
        {
            using var factory = new AuditusApiFactory(services => services.AddScoped(provider =>
                new SignInAtHouseStartCheck(provider.GetRequiredService<IOwnerAccountRepository>(), marker)));

            var failure = Should.Throw<Exception>(() => factory.CreateClient());

            failure.ToString().ShouldContain(SignInAtHouseStartCheck.NotMarkedProblem);
        }
        finally
        {
            File.Delete(marker);
        }
    }
}
