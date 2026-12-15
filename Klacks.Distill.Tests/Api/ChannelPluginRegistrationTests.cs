// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.ChannelPlugins;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.ChannelPlugins;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Tests.ChannelPlugins;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The channel plugin services come from the application's own registration: the real runner, the plugin chat reader, the plugin
/// link builder and every plugin handler resolve, and a small package runs through the registered runner, with only the transport
/// under the guarded plugin client replaced.
/// </summary>
[TestFixture]
public sealed class ChannelPluginRegistrationTests
{
    private PluginReplayHandler _transport = null!;
    private DistillApiFactory _factory = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _transport = new PluginReplayHandler(_ => PluginReplayHandler.Json("""{"by":"bob","text":"Hello"}"""));
        _factory = new DistillApiFactory(services => services
            .AddHttpClient(ChannelPluginHttpConstants.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => _transport));
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _factory.Dispose();
        _transport.Dispose();
    }

    [Test]
    public async Task Every_plugin_service_resolves_from_the_registration()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;

        services.GetRequiredService<IChannelPluginRunner>().ShouldBeOfType<ChannelPluginRunner>();
        services.GetServices<IChatSourceKindReader>().OfType<PluginChatReader>().ShouldHaveSingleItem();
        services.GetServices<INoteLinkBuilder>().OfType<PluginNoteLinkBuilder>().ShouldHaveSingleItem();
        services.GetRequiredService<PluginAccountRuntime>().ShouldNotBeNull();
        services.GetRequiredService<IRequestHandler<GetChannelPluginsQuery, IReadOnlyList<ChannelPluginSummary>>>().ShouldNotBeNull();
        services.GetRequiredService<IRequestHandler<PreviewChannelPluginCommand, ChannelPluginPreviewOutcome>>().ShouldNotBeNull();
        services.GetRequiredService<IRequestHandler<InstallChannelPluginCommand, ChannelPluginInstallOutcome>>().ShouldNotBeNull();
        services.GetRequiredService<IRequestHandler<SetChannelPluginEnabledCommand, bool>>().ShouldNotBeNull();
        services.GetRequiredService<IRequestHandler<DeleteChannelPluginCommand, ChannelPluginRemoval>>().ShouldNotBeNull();
        services.GetRequiredService<IRequestHandler<CreatePluginAccountCommand, CreatePluginAccountOutcome>>().ShouldNotBeNull();
        services.GetRequiredService<IRequestHandler<ReplacePluginAccountSecretCommand, ReplacePluginSecretOutcome>>().ShouldNotBeNull();
        services.GetRequiredService<IRequestHandler<TestSourceAccountConnectionCommand, SourceConnectionTestResult?>>().ShouldNotBeNull();
    }

    [Test]
    public async Task A_small_package_runs_through_the_registered_runner()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var runner = scope.ServiceProvider.GetRequiredService<IChannelPluginRunner>();
        var input = PluginSandboxFixture.Input(PluginSandboxFixture.Module(
            "return { userId: 'u1', userName: 'Owner' };",
            readOne: "const answer = ctx.call('item', { path: { id: id } }); "
                + "return { id: id, kind: 'reply', senderName: answer.json.by, text: answer.json.text, createdUtc: '2026-12-15T10:00:00Z' };"));

        var result = await runner.ReadOneAsync(input, "8863", null, CancellationToken.None);

        result.Outcome.ShouldBe(PluginRunOutcome.Ok);
        result.Message.ShouldNotBeNull().Notification.Text.ShouldBe("Hello");
        _transport.Requests.ShouldHaveSingleItem().Uri.ShouldBe(new Uri("https://hacker-news.firebaseio.com/v0/item/8863.json"));
    }
}
