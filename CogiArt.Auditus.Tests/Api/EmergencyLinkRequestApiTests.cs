// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>A link redeemed in the running application: what its session may do, what it may not, and that it ends.</summary>
[TestFixture]
[NonParallelizable]
public class EmergencyLinkRequestApiTests
{
    private const string NotesPath = "/api/notes";
    private const string AccountsPath = "/api/source-accounts";
    private const string PasskeyOptionsPath = "/api/session/passkeys/options";

    private AuditusApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.EndSessionsAsync();
        await TestDatabase.RemoveOwnerAsync();
        _factory = new AuditusApiFactory();
        (await _factory.CreateSignedInClientAsync()).Dispose();

        await OwnerMoveMark.SetAsync(OwnDoorMarks.AtHouse);
        _client = _factory.CreateGuardedClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<EmergencyLink>().ExecuteDeleteAsync();
        }

        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task A_redeemed_link_reads_notes_adds_no_account_and_no_passkey_and_ends()
    {
        var value = RandomNumberGenerator.GetBytes(SignInProtocol.ValueBytes);
        await SeedLinkAsync(value);

        (await _client.PostAsJsonAsync("/" + SignInRoutes.Once, new { value = Base64Url.EncodeToString(value) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.GetAsync(NotesPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.PostAsJsonAsync(AccountsPath, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _client.PostAsync(PasskeyOptionsPath, null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<EmergencyLink>().ExecuteUpdateAsync(setters => setters.SetProperty(link => link.InvalidatedUtc, DateTime.UtcNow));
        }

        (await _client.GetAsync(NotesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task SeedLinkAsync(byte[] value)
    {
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        context.Add(new EmergencyLink
        {
            Id = Guid.NewGuid(), ValueHash = Convert.ToHexStringLower(SHA256.HashData(value)), CreatedUtc = now,
            ExpiresUtc = now + EmergencyLinkRules.LinkLifetime,
        });
        await context.SaveChangesAsync();
    }
}
