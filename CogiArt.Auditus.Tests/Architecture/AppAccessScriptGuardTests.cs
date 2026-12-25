// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Tests.Integration;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// <c>deploy/install-release.sh</c> asks the database for access that only a newer release limits correctly, by the names of tables and
/// columns; they are the ones of the code. A release says in <c>RELEASE</c> that it reads them exactly when its model has them.
/// </summary>
[TestFixture]
public partial class AppAccessScriptGuardTests
{
    [GeneratedRegex("^readonly app_access_line=\"([^\"]+)\"", RegexOptions.Multiline)]
    private static partial Regex ReleaseWord();

    [Test]
    public void The_question_names_the_tables_and_columns_of_the_code()
    {
        var sql = InstallReleaseScript.AppAccessSql();

        using var context = TestDatabase.CreateContext();
        ShouldName<McpAccessToken>(nameof(McpAccessToken.IssuedFor), nameof(McpAccessToken.RevokedUtc), nameof(McpAccessToken.ExpiresUtc));
        ShouldName<AppLinkClient>(nameof(AppLinkClient.PairedByRoot), nameof(AppLinkClient.State), nameof(AppLinkClient.CodeExpiresUtc));
        sql.ShouldContain($"'{AppLinkClientState.Active}'");
        sql.ShouldContain($"'{AppLinkClientState.Waiting}'");

        void ShouldName<T>(params string[] properties)
        {
            var entity = context.Model.FindEntityType(typeof(T)).ShouldNotBeNull();
            sql.ShouldContain($"public.{entity.GetTableName()}");
            foreach (var property in properties)
            {
                sql.ShouldContain(entity.FindProperty(property).ShouldNotBeNull().GetColumnName());
            }
        }
    }

    [Test]
    public void The_release_says_that_it_reads_them()
    {
        var deploy = Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy");
        var word = ReleaseWord().Match(File.ReadAllText(Path.Combine(deploy, "install-release.sh"))).Groups[1].Value;

        word.ShouldNotBeEmpty();
        File.ReadAllLines(Path.Combine(deploy, "build-release.sh")).ShouldContain($"{word} 1");
    }
}
