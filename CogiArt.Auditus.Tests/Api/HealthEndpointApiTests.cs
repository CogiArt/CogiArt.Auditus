// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// <c>/health</c> answers an installer or updater without a session whether the API is up and reaches its database: 200 <c>Healthy</c>
/// or 503 <c>Unhealthy</c>, nothing else, never cached, never the UI's index page (the factory runs with a UI build, whose anonymous
/// fallback would otherwise answer the path).
/// </summary>
[TestFixture]
public class HealthEndpointApiTests
{
    private const string IndexMarker = "<html data-test-index></html>";
    private const string PlainText = "text/plain";
    private const string FailureText = "SECRET-FAILURE-TEXT-4b1c";

    private string _uiRoot = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _uiRoot = Path.Combine(Path.GetTempPath(), $"auditus-health-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_uiRoot);
        await File.WriteAllTextAsync(Path.Combine(_uiRoot, UiHosting.IndexFile), IndexMarker);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => Directory.Delete(_uiRoot, recursive: true);

    [Test]
    public async Task Get_without_a_session_reports_healthy_and_is_not_the_index_page()
    {
        using var factory = new AuditusApiFactory(uiRootPath: _uiRoot);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(HealthEndpoint.Path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(nameof(HealthStatus.Healthy));
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe(PlainText);
    }

    [Test]
    public async Task Head_without_a_session_reports_healthy()
    {
        using var factory = new AuditusApiFactory(uiRootPath: _uiRoot);
        using var client = factory.CreateClient();

        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, HealthEndpoint.Path));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_failing_database_check_answers_503_without_any_detail()
    {
        using var factory = new AuditusApiFactory(
            services => services.Configure<HealthCheckServiceOptions>(options =>
            {
                options.Registrations.Clear();
                options.Registrations.Add(new HealthCheckRegistration(
                    HealthEndpoint.DatabaseCheckName,
                    _ => new FailingCheck(),
                    failureStatus: null,
                    tags: null));
            }),
            uiRootPath: _uiRoot);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(HealthEndpoint.Path);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldBe(nameof(HealthStatus.Unhealthy));
        body.ShouldNotContain(FailureText);
    }

    [Test]
    public async Task A_write_is_not_a_health_check()
    {
        using var factory = new AuditusApiFactory(uiRootPath: _uiRoot);
        using var guarded = factory.CreateGuardedClient();
        using var unguarded = factory.CreateClient();

        var withHeader = await guarded.PostAsync(HealthEndpoint.Path, content: null);
        var withoutHeader = await unguarded.PostAsync(HealthEndpoint.Path, content: null);

        withHeader.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        withoutHeader.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private sealed class FailingCheck : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(HealthCheckResult.Unhealthy(FailureText, new InvalidOperationException(FailureText)));
    }
}
