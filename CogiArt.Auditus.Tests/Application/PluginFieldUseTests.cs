// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.Tests.ChannelPlugins;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// The fieldInUse rule of an update: a dropped field that a stored account fills is in use, a dropped secret field is in use as
/// soon as accounts exist, an unused dropped field is not, and without a readable installed package every filled key must remain.
/// </summary>
[TestFixture]
public sealed class PluginFieldUseTests
{
    private const string UserField = """{ "key": "user", "type": "text", "label": "User name", "required": true, "maxLength": 100 },""";
    private const string ExtraSecret = """{ "key": "extra", "type": "secret", "label": "Extra" },""";

    private static readonly PluginManifest Base = ManifestOf(PluginZip.Manifest);
    private static readonly PluginManifest WithoutUser = ManifestOf(PluginZip.Manifest.Replace(UserField, string.Empty, StringComparison.Ordinal));
    private static readonly PluginManifest WithExtraSecret = ManifestOf(PluginZip.Manifest.Replace(UserField, UserField + ExtraSecret, StringComparison.Ordinal));

    [Test]
    public void The_variants_differ_from_the_base()
    {
        WithoutUser.Fields.Select(field => field.Key).ShouldBe(["server", "token"]);
        WithExtraSecret.Fields.Select(field => field.Key).ShouldBe(["server", "user", "extra", "token"]);
    }

    [Test]
    public void A_dropped_field_that_an_account_fills_is_in_use() =>
        PluginFieldUse.AnyInUse(Base, WithoutUser, ["{\"user\":\"me\"}"]).ShouldBeTrue();

    [Test]
    public void A_dropped_field_that_no_account_fills_is_not_in_use()
    {
        PluginFieldUse.AnyInUse(Base, WithoutUser, ["{\"server\":\"example.org\"}"]).ShouldBeFalse();
        PluginFieldUse.AnyInUse(Base, WithoutUser, []).ShouldBeFalse();
    }

    [Test]
    public void A_dropped_secret_field_is_in_use_while_accounts_exist()
    {
        PluginFieldUse.AnyInUse(WithExtraSecret, Base, ["{}"]).ShouldBeTrue();
        PluginFieldUse.AnyInUse(WithExtraSecret, Base, []).ShouldBeFalse();
    }

    [Test]
    public void Without_a_readable_installed_package_every_filled_key_must_remain()
    {
        PluginFieldUse.AnyInUse(null, WithoutUser, ["{\"user\":\"me\"}"]).ShouldBeTrue();
        PluginFieldUse.AnyInUse(null, Base, ["{\"user\":\"me\"}"]).ShouldBeFalse();
    }

    [Test]
    public void An_unchanged_manifest_is_never_in_use() => PluginFieldUse.AnyInUse(Base, Base, ["{\"user\":\"me\"}"]).ShouldBeFalse();

    private static PluginManifest ManifestOf(string manifest)
    {
        manifest.ShouldContain("\"key\": \"server\"");
        var read = new PluginPackageReader(null, new PluginScriptShape()).Read(PluginZip.WithManifest(manifest));
        read.Refusal.ShouldBeNull();
        return read.Package!.Manifest;
    }
}
