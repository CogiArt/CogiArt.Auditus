// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Auditus.Tests.Architecture;
using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// The statements of <c>scripts/reset-password.ps1</c>, read from the script itself.
/// </summary>
internal static class ResetScript
{
    /// <returns>The text the script hands to psql, with its number variables filled in</returns>
    internal static string DeleteSql()
    {
        var script = File.ReadAllText(
            Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, "scripts", "reset-password.ps1"));
        var assignment = Regex.Match(script, """^\$deleteSql = (?:"[^"]*"\s*\+\s*)*"[^"]*" *\r?$""", RegexOptions.Multiline);
        assignment.Success.ShouldBeTrue();
        var sql = string.Concat(Regex.Matches(assignment.Value, "\"([^\"]*)\"").Select(part => part.Groups[1].Value));
        return Regex.Replace(sql, @"\$(\w+)", variable =>
            Regex.Match(script, $@"^\${variable.Groups[1].Value} = (\d+)", RegexOptions.Multiline).Groups[1].Value);
    }
}
