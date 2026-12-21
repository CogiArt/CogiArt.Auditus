// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Persistence;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

[TestFixture]
public class DatabaseHealthCheckTests
{
    [Test]
    public async Task The_test_database_is_healthy()
    {
        await using var context = TestDatabase.CreateContext();

        var result = await new DatabaseHealthCheck(context, new DatabaseHealthCache(TimeProvider.System)).CheckHealthAsync(new HealthCheckContext());

        result.Status.ShouldBe(HealthStatus.Healthy);
    }

    [Test]
    public async Task A_database_that_cannot_be_asked_is_unhealthy_without_any_detail()
    {
        var context = TestDatabase.CreateContext();
        await context.DisposeAsync();

        var result = await new DatabaseHealthCheck(context, new DatabaseHealthCache(TimeProvider.System)).CheckHealthAsync(new HealthCheckContext());

        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Exception.ShouldBeNull();
        result.Description.ShouldBeNull();
    }
}
