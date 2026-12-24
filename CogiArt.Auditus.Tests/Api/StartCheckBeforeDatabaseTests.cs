// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Tests.Integration;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The start of the application when the library's start check refuses it (here: a resolved host filter that allows every host, which
/// only that check looks at): the database stays as it was. Checked on an empty database (no table, so no migration history either)
/// and on a current one (same history, same columns, no seeded row), and in both no setup code is issued. The control starts the same
/// installation without the refused setting and sees the seeded rows and the setup code.
/// </summary>
[TestFixture]
[NonParallelizable]
public class StartCheckBeforeDatabaseTests
{
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string AnyHost = "*";

    private const string ColumnsSql =
        "SELECT concat_ws('.', table_name, column_name, data_type, is_nullable) AS \"Value\" FROM information_schema.columns " +
        "WHERE table_schema = 'public' ORDER BY 1";

    private const string ProviderRowsSql = "SELECT count(*)::int AS \"Value\" FROM llm_provider_setting";

    private string _folder = null!;
    private string _codeFile = null!;
    private AuditusApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"auditus-start-check-{Guid.NewGuid():N}");
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory?.Dispose();
        _factory = null;
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task A_refused_start_leaves_an_empty_database_empty()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("DROP SCHEMA public CASCADE; CREATE SCHEMA public;");
        }

        StartRefused();

        (await ColumnsAsync()).ShouldBeEmpty();
        File.Exists(_codeFile).ShouldBeFalse();
    }

    [Test]
    public async Task A_refused_start_leaves_history_schema_and_rows_of_a_current_database()
    {
        var history = await HistoryAsync();
        var columns = await ColumnsAsync();

        StartRefused();

        (await HistoryAsync()).ShouldBe(history);
        (await ColumnsAsync()).ShouldBe(columns);
        (await ProviderRowsAsync()).ShouldBe(0);
        File.Exists(_codeFile).ShouldBeFalse();
    }

    [Test]
    public async Task Control_an_accepted_start_seeds_rows_and_issues_the_setup_code()
    {
        _factory = new AuditusApiFactory(settings: InternetModeApiTests.InternetSettings(_codeFile, ProxyNetwork));

        using var client = _factory.CreateClient();

        (await ProviderRowsAsync()).ShouldBeGreaterThan(0);
        File.Exists(_codeFile).ShouldBeTrue();
    }

    private void StartRefused()
    {
        _factory = new AuditusApiFactory(
            overrides: services => services.PostConfigure<HostFilteringOptions>(filtering => filtering.AllowedHosts = [AnyHost]),
            settings: InternetModeApiTests.InternetSettings(_codeFile, ProxyNetwork));

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString()
            .ShouldContain(KcHostingConfigurationCheck.ResolvedAllowedHostsProblem);
    }

    private static async Task<List<string>> HistoryAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Database.GetAppliedMigrationsAsync()).ToList();
    }

    private static async Task<List<string>> ColumnsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database.SqlQueryRaw<string>(ColumnsSql).ToListAsync();
    }

    private static async Task<int> ProviderRowsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database.SqlQueryRaw<int>(ProviderRowsSql).SingleAsync();
    }
}
