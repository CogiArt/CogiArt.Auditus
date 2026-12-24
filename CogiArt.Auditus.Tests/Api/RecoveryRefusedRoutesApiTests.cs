// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Settings a session restricted to the recovery way may read and not change, through the real pipeline: the reading schedule, the
/// briefing, the speech settings, spoken replies and the profile picture.
/// </summary>
[TestFixture]
public class RecoveryRefusedRoutesApiTests
{
    private const string RestrictSql = "UPDATE owner_session SET recovery_restricted = true";

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TestCase("/api/settings/polling")]
    [TestCase("/api/settings/briefing")]
    [TestCase("/api/speech/settings")]
    [TestCase("/api/speech/voice/spoken-replies")]
    [TestCase("/api/profile/picture")]
    public async Task A_recovery_session_may_not_change_the_setting(string path)
    {
        await ExecuteAsync(RestrictSql);

        var response = await _client.PutAsJsonAsync(path, new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(UnrestrictedSessionRequirement.ResponseHeaderName).Single()
            .ShouldBe(UnrestrictedSessionRequirement.ResponseHeaderValue);
    }

    [TestCase("/api/settings/polling")]
    [TestCase("/api/settings/briefing")]
    [TestCase("/api/speech/settings")]
    [TestCase("/api/speech/voice")]
    public async Task A_recovery_session_may_still_read(string path)
    {
        await ExecuteAsync(RestrictSql);

        (await _client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Database.ExecuteSqlRawAsync(sql)).ShouldBeGreaterThan(0);
    }
}
