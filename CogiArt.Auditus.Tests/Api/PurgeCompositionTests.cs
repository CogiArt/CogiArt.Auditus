// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The application's own registrations build the purge service and its repository per scope, with scope validation and build
/// validation switched on, and the pipeline the application hands out is still the status-recording one (the purge sits inside it).
/// </summary>
[TestFixture]
public class PurgeCompositionTests
{
    [Test]
    public void The_purge_is_built_per_scope_with_no_captive_dependency()
    {
        using var baseFactory = new AuditusApiFactory();
        using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseDefaultServiceProvider(options =>
        {
            options.ValidateScopes = true;
            options.ValidateOnBuild = true;
        }));

        Should.Throw<InvalidOperationException>(() => factory.Services.GetRequiredService<NotePurgeService>());
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<NotePurgeService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IMessagePurgeRepository>().ShouldBeOfType<MessagePurgeRepository>();
        scope.ServiceProvider.GetRequiredService<IDistillPipeline>().ShouldBeOfType<StatusRecordingPipeline>();
    }
}
