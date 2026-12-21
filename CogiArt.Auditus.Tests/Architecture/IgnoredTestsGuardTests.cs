// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// No test is switched off silently: the tests marked with <c>[Ignore]</c> are exactly the names on the list below. The list only
/// shrinks. A new <c>[Ignore]</c> fails here until a reviewed entry with its reason is added; a test that runs again must leave the list.
/// </summary>
[TestFixture]
public sealed partial class IgnoredTestsGuardTests
{
    private static readonly string[] AllowedIgnoredTests =
    [
        "A_stored_answer_with_a_sender_beyond_the_dictionary_is_masked_in_the_next_turn",
        "The_built_in_pin_vouches_for_every_target_of_the_published_release",
    ];

    private static readonly string[] SkippedFolders = ["bin", "obj"];

    [Test]
    public void The_ignored_tests_are_exactly_the_reviewed_list()
    {
        var testsRoot = Path.Combine(RepositoryPaths.RepositoryRoot(), "CogiArt.Auditus.Tests");
        var ignored = Directory.EnumerateFiles(testsRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !SkippedFolders.Any(folder => path.Contains(Path.DirectorySeparatorChar + folder + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            .SelectMany(IgnoredMethodsOf)
            .Order(StringComparer.Ordinal)
            .ToList();

        ignored.ShouldBe(AllowedIgnoredTests.Order(StringComparer.Ordinal).ToList());
    }

    private static IEnumerable<string> IgnoredMethodsOf(string path)
    {
        var lines = File.ReadAllLines(path);
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].TrimStart().StartsWith("[Ignore(", StringComparison.Ordinal))
            {
                continue;
            }

            var next = lines.Skip(index + 1).Select(line => MethodName().Match(line)).First(match => match.Success);
            yield return next.Groups["name"].Value;
        }
    }

    [GeneratedRegex(@"^\s*public\s+(?:async\s+)?(?:Task|void)\s+(?<name>\w+)\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex MethodName();
}
