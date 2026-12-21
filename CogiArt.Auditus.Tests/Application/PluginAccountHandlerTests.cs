// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Handlers;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.Concurrency;
using CogiArt.Auditus.Api.Infrastructure.Security;
using CogiArt.Auditus.Tests.ChannelPlugins;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// Creating a channel plugin account and replacing its secret: values are checked against the manifest before the plugin runs; the
/// check's user gives the keyed external id and the plain user id; the account is notify-only and its secret JSON encrypted; a
/// refused credential, a missing plugin and a second account of the same user store nothing; a new secret is stored only when the
/// check answers the same user.
/// </summary>
[TestFixture]
public sealed class PluginAccountHandlerTests
{
    private const string PluginId = "hacker-news";
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private InMemoryChannelPluginRepository _plugins = null!;
    private InMemorySourceAccountRepository _accounts = null!;
    private FakeChannelPluginRunner _runner = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public void SetUp()
    {
        _plugins = new InMemoryChannelPluginRepository();
        var package = PluginZip.Valid();
        _plugins.Plugins[PluginId] = new ChannelPlugin
        {
            Id = PluginId, Version = "1.0.0", Name = "Hacker News", Package = package, Sha256 = PluginPackageReader.HashOf(package),
            IsEnabled = true,
        };
        _accounts = new InMemorySourceAccountRepository(conditionalWrites: true);
        _runner = new FakeChannelPluginRunner { Check = new PluginCheckResult(PluginRunOutcome.Ok, new PluginAccountIdentity("u1", "Owner")) };
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
    }

    [Test]
    public async Task An_account_is_created_notify_only_with_the_keyed_id_and_the_encrypted_secret()
    {
        var outcome = await CreateAsync(Values());

        outcome.Result.ShouldBe(CreatePluginAccountResult.Created);
        var account = (await _accounts.FindAsync(outcome.Created!.Id, CancellationToken.None))!;
        account.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        account.Host.ShouldBe("example.org");
        account.PluginUserId.ShouldBe("u1");
        account.ExternalUserId.ShouldBe(PluginAccountKey.Of(PluginId, "example.org", "u1"));
        PluginFieldValues.Read(account.PluginSettings).ShouldBe(new Dictionary<string, string> { ["server"] = "example.org", ["user"] = "me" });
        PluginFieldValues.Read(_protector.Unprotect(account.ProtectedSecret)).ShouldBe(new Dictionary<string, string> { ["token"] = "secret-token" });
        _runner.Checks.ShouldHaveSingleItem().Account.ShouldBeNull();
        (await CreateAsync(Values())).Result.ShouldBe(CreatePluginAccountResult.AlreadyExists);
    }

    [Test]
    public async Task Refused_values_are_answered_with_the_field_before_the_plugin_runs()
    {
        var values = Values();
        values.Remove("token");
        var missing = await CreateAsync(values);
        (missing.Result, missing.Field).ShouldBe((CreatePluginAccountResult.Invalid, "token"));

        values = Values();
        values["server"] = "localhost";
        (await CreateAsync(values)).Field.ShouldBe("server");

        values = Values();
        values["unknown"] = "x";
        var unknown = await CreateAsync(values);
        (unknown.Result, unknown.Field).ShouldBe((CreatePluginAccountResult.Invalid, null));

        values = Values();
        values["token"] = new string('k', PluginSecretRules.MinSecretChars - 1);
        var tooShort = await CreateAsync(values);
        (tooShort.Result, tooShort.Field).ShouldBe((CreatePluginAccountResult.Invalid, "token"));
        _runner.Checks.ShouldBeEmpty();
    }

    [TestCase(PluginRunOutcome.SignInRequired, CreatePluginAccountResult.CredentialRefused)]
    [TestCase(PluginRunOutcome.RateLimited, CreatePluginAccountResult.RateLimited)]
    [TestCase(PluginRunOutcome.Failed, CreatePluginAccountResult.Unavailable)]
    public async Task A_check_that_did_not_end_ok_stores_nothing(PluginRunOutcome outcome, CreatePluginAccountResult expected)
    {
        _runner.Check = new PluginCheckResult(outcome, null);
        (await CreateAsync(Values())).Result.ShouldBe(expected);
        _accounts.Calls.ShouldNotContain(call => call.StartsWith("AddPlugin"));
    }

    [Test]
    public async Task A_missing_plugin_is_refused_without_a_run()
    {
        _plugins.Plugins[PluginId].IsEnabled = false;
        (await CreateAsync(Values())).Result.ShouldBe(CreatePluginAccountResult.PluginMissing);
        _runner.Checks.ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_secret_is_stored_only_for_the_same_user()
    {
        var created = await CreateAsync(Values());
        var id = created.Created!.Id;
        var handler = new ReplacePluginAccountSecretCommandHandler(
            _accounts, Runtime(), _runner, _protector, NullLogger<ReplacePluginAccountSecretCommandHandler>.Instance);
        var input = new PluginSecretInput { Values = new Dictionary<string, string> { ["token"] = "renewed-token" } };

        _runner.Check = new PluginCheckResult(PluginRunOutcome.Ok, new PluginAccountIdentity("u2", "Other"));
        (await handler.Handle(new ReplacePluginAccountSecretCommand(id, input), CancellationToken.None)).Result
            .ShouldBe(ReplacePluginSecretResult.WrongUser);

        var shortSecret = new PluginSecretInput { Values = new Dictionary<string, string> { ["token"] = "short" } };
        var checks = _runner.Checks.Count;
        var refused = await handler.Handle(new ReplacePluginAccountSecretCommand(id, shortSecret), CancellationToken.None);
        (refused.Result, refused.Field).ShouldBe((ReplacePluginSecretResult.Invalid, "token"));
        _runner.Checks.Count.ShouldBe(checks);

        var notSecret = new PluginSecretInput { Values = new Dictionary<string, string> { ["user"] = "x" } };
        (await handler.Handle(new ReplacePluginAccountSecretCommand(id, notSecret), CancellationToken.None)).Result
            .ShouldBe(ReplacePluginSecretResult.Invalid);

        _runner.Check = new PluginCheckResult(PluginRunOutcome.Ok, new PluginAccountIdentity("u1", "Owner"));
        (await handler.Handle(new ReplacePluginAccountSecretCommand(id, input), CancellationToken.None)).Result
            .ShouldBe(ReplacePluginSecretResult.Replaced);
        var account = (await _accounts.FindAsync(id, CancellationToken.None))!;
        PluginFieldValues.Read(_protector.Unprotect(account.ProtectedSecret))!["token"].ShouldBe("renewed-token");
        _runner.Checks[^1].Settings["user"].ShouldBe("me");
    }

    private PluginAccountRuntime Runtime() => new(_plugins, new PluginPackageReader(null, new PluginScriptShape()));

    private Task<CreatePluginAccountOutcome> CreateAsync(Dictionary<string, string> values) =>
        new CreatePluginAccountCommandHandler(
                _accounts, Runtime(), _runner, _protector, new FixedClock(Now), new MailboxCreationLock(),
                NullLogger<CreatePluginAccountCommandHandler>.Instance)
            .Handle(new CreatePluginAccountCommand(new PluginAccountInput { PluginId = PluginId, Values = values }), CancellationToken.None);

    private static Dictionary<string, string> Values() => new(StringComparer.Ordinal)
    {
        ["server"] = "Example.org",
        ["user"] = " me ",
        ["token"] = "secret-token",
    };
}
