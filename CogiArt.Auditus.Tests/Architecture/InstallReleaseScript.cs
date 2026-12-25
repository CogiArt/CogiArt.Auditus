// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The statements <c>deploy/install-release.sh</c> sends to the database, read from the script itself.
/// </summary>
internal static class InstallReleaseScript
{
    private const string DerivedSessionsFunction = "derived_sessions_sql() {\n";
    private const string AppAccessFunction = "app_access_sql() {\n";
    private const string Start = "cat <<'SQL'\n";
    private const string End = "\nSQL\n";

    /// <summary>Ends the derived sessions.</summary>
    internal static string DerivedSessionsSql() => SqlOf(DerivedSessionsFunction);

    /// <summary>Counts the access an earlier release does not limit correctly.</summary>
    internal static string AppAccessSql() => SqlOf(AppAccessFunction);

    private static string SqlOf(string function)
    {
        var script = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", "install-release.sh"))
            .ReplaceLineEndings("\n");
        var body = script.IndexOf(function, StringComparison.Ordinal);
        if (body < 0)
        {
            throw new InvalidOperationException($"install-release.sh has no function {function.TrimEnd()}");
        }

        var start = script.IndexOf(Start, body, StringComparison.Ordinal) + Start.Length;
        return script[start..script.IndexOf(End, start, StringComparison.Ordinal)];
    }
}
