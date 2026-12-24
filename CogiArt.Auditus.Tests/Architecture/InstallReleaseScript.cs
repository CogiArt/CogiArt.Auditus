// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The statement <c>deploy/install-release.sh</c> ends the derived sessions with, read from the script itself.
/// </summary>
internal static class InstallReleaseScript
{
    private const string Start = "cat <<'SQL'\n";
    private const string End = "\nSQL\n";

    internal static string DerivedSessionsSql()
    {
        var script = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", "install-release.sh"))
            .ReplaceLineEndings("\n");
        var start = script.IndexOf(Start, StringComparison.Ordinal) + Start.Length;
        return script[start..script.IndexOf(End, start, StringComparison.Ordinal)];
    }
}
