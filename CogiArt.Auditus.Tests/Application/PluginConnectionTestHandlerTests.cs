// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Handlers;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Tests.Api;
using CogiArt.Auditus.Tests.ChannelPlugins;
using CogiArt.Auditus.Tests.Telegram;
using NSubstitute;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The connection test of a channel plugin account runs the plugin's check: the same user is connected, another user is failed, a
/// sign-in request marks the account, and a missing or switched-off plugin is PluginMissing without a run.
/// </summary>
[TestFixture]
public sealed class PluginConnectionTestHandlerTests
{
    private const string PluginId = "hacker-news";
    private const string Host = "example.org";
    private const string UserId = "u1";

    private ISourceAccountRepository _repository = null!;
    private IMailboxCredentialResolver _credentials = null!;
    private InMemoryChannelPluginRepository _plugins = null!;
    private FakeChannelPluginRunner _runner = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public void SetUp()
    {
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Plugin, AuthKind = SourceAuthKind.PluginCredential, DisplayName = "Plugin", Host = Host,
            UserName = "Owner", ProtectedSecret = "protected", PluginId = PluginId, PluginSettings = "{\"server\":\"example.org\",\"user\":\"me\"}",
            PluginUserId = UserId, ExternalUserId = PluginAccountKey.Of(PluginId, Host, UserId),
        };
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _credentials = Substitute.For<IMailboxCredentialResolver>();
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken("{\"token\":\"secret\"}")));
        _plugins = new InMemoryChannelPluginRepository();
        var package = PluginZip.Valid();
        _plugins.Plugins[PluginId] = new ChannelPlugin
        {
            Id = PluginId, Version = "1.0.0", Name = "Hacker News", Package = package, Sha256 = PluginPackageReader.HashOf(package),
            IsEnabled = true,
        };
        _runner = new FakeChannelPluginRunner();
        _handler = new TestSourceAccountConnectionCommandHandler(
            _repository, _credentials, Substitute.For<ISourceConnectionTester>(), new FakeSlackTokenVerifier(),
            TelegramAccountSessions.Create(new FakeTelegram(), _repository, _credentials, Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(), new FakeHackerNewsUserLookup(),
            Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(), new SignInHaltLedger(),
            new PluginAccountRuntime(_plugins, new PluginPackageReader(null, new PluginScriptShape())), _runner);
    }

    [Test]
    public async Task The_same_user_is_connected_and_the_check_runs_without_an_account()
    {
        _runner.Check = new PluginCheckResult(PluginRunOutcome.Ok, new PluginAccountIdentity(UserId, "Owner"));

        var result = await TestAsync();

        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        _runner.Checks.ShouldHaveSingleItem().Account.ShouldBeNull();
    }

    [Test]
    public async Task Another_user_is_failed()
    {
        _runner.Check = new PluginCheckResult(PluginRunOutcome.Ok, new PluginAccountIdentity("u2", "Other"));

        (await TestAsync()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_sign_in_request_marks_the_account()
    {
        _runner.Check = new PluginCheckResult(PluginRunOutcome.SignInRequired, null);

        (await TestAsync()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        await _repository.Received(1).MarkNeedsSignInAsync(_account.Id, "protected", Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_switched_off_plugin_is_plugin_missing_without_a_run()
    {
        _plugins.Plugins[PluginId].IsEnabled = false;

        (await TestAsync()).Kind.ShouldBe(SourceConnectionTestKind.PluginMissing);
        _runner.Checks.ShouldBeEmpty();
    }

    private async Task<SourceConnectionTestResult> TestAsync() =>
        (await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None))!;
}
