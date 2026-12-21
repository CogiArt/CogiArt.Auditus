// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Infrastructure.Identity;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

[TestFixture]
public class TestHostMicrosoftIsolationTests
{
    private const string MicrosoftLoginUrl = "https://login.microsoftonline.com/common/oauth2/v2.0/devicecode";

    private AuditusApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = AuditusApiFactory.StartOnKestrel(_ => { });
    }

    [TearDown]
    public void TearDown() => _factory.Dispose();

    [Test]
    public void The_test_host_knows_no_microsoft_application_id()
    {
        var options = _factory.Services.GetRequiredService<IOptions<MicrosoftSignInOptions>>().Value;

        options.ClientId.ShouldBeEmpty();
        options.IsConfigured.ShouldBeFalse();
    }

    [Test]
    public async Task The_microsoft_login_client_cannot_reach_the_internet()
    {
        var client = _factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient(MicrosoftIdentityConstants.HttpClientName);

        await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync(MicrosoftLoginUrl));
    }
}
