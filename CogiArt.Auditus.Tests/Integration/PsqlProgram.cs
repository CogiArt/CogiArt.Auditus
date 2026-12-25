// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Auditus.Tests.Integration;

/// <summary>
/// Finds the psql program through <c>PGBIN</c>, the <c>PATH</c> or the usual installation folders. Opens no connection.
/// </summary>
internal static class PsqlProgram
{
    /// <returns>The path of psql; without it the running test is skipped on a developer computer and fails where the variable
    /// <c>CI</c> is set</returns>
    internal static string Require()
    {
        var name = OperatingSystem.IsWindows() ? "psql.exe" : "psql";
        var found = new[] { Environment.GetEnvironmentVariable("PGBIN") }
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
            .Concat(VersionFolders(@"C:\PostgreSQL"))
            .Concat(VersionFolders(@"C:\Program Files\PostgreSQL"))
            .Concat(VersionFolders("/usr/lib/postgresql"))
            .Where(folder => !string.IsNullOrWhiteSpace(folder))
            .Select(folder => Path.Combine(folder!, name))
            .FirstOrDefault(File.Exists);
        if (found is null)
        {
            Environment.GetEnvironmentVariable("CI").ShouldBeNullOrEmpty("psql is missing on the build server");
            Assert.Ignore("psql is not installed on this computer.");
        }

        return found!;
    }

    private static IEnumerable<string> VersionFolders(string root) =>
        Directory.Exists(root) ? Directory.GetDirectories(root).Select(folder => Path.Combine(folder, "bin")) : [];
}
