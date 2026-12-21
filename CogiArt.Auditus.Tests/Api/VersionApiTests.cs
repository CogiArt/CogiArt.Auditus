// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Tests.Integration;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// <c>GET /api/version</c> names the product version of the running build, only to the signed-in owner.
/// </summary>
[TestFixture]
public class VersionApiTests
{
    private const string VersionPath = "/api/version";
    private const string VersionProperty = "version";

    private AuditusApiFactory _factory = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        _factory = new AuditusApiFactory();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [Test]
    public async Task Without_a_session_the_version_is_not_told()
    {
        using var client = _factory.CreateGuardedClient();

        var response = await client.GetAsync(VersionPath);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_signed_in_owner_reads_the_product_version()
    {
        using var client = await _factory.CreateSignedInClientAsync();

        var response = await client.GetAsync(VersionPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe([VersionProperty]);
        body.GetProperty(VersionProperty).GetString().ShouldBe(ProductVersion.Current);
    }
}
