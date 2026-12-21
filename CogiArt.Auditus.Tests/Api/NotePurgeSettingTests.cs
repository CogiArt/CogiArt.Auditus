// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Tests.Architecture;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The purge is on by default (owner decision of 2026-11-29) and <c>Auditus:NotePurgeEnabled</c> set to false is the emergency brake:
/// the default of the option, the value the running application binds with and without the key, and no shipped settings file that
/// could switch it off unnoticed.
/// </summary>
[TestFixture]
public class NotePurgeSettingTests
{
    private const string Key = "Auditus:NotePurgeEnabled";
    private const string KeyName = "NotePurgeEnabled";

    [Test]
    public void The_purge_is_on_by_default()
    {
        new AuditusOptions().NotePurgeEnabled.ShouldBeTrue();
    }

    [Test]
    public void The_application_binds_the_key_and_starts_with_the_purge_on()
    {
        using var on = new AuditusApiFactory();
        on.Services.GetRequiredService<IOptions<AuditusOptions>>().Value.NotePurgeEnabled.ShouldBeTrue();

        using var baseFactory = new AuditusApiFactory();
        using var off = baseFactory.WithWebHostBuilder(builder => builder.UseSetting(Key, "false"));
        off.Services.GetRequiredService<IOptions<AuditusOptions>>().Value.NotePurgeEnabled.ShouldBeFalse();
    }

    [TestCase("appsettings.json")]
    [TestCase("appsettings.Development.json")]
    public void No_shipped_settings_file_names_the_key(string file)
    {
        File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), file)).ShouldNotContain(KeyName);
    }
}
