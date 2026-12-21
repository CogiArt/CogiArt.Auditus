// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// No text that Auditus ships to a browser or to the model names a script: a server installation has none, and a normal user
/// cannot run one. Covered are the four language files of the web UI, the knowledge nuggets and the setup playbooks. The only exceptions
/// are listed in <see cref="AllowedScriptsByNugget"/>: the nugget of the Windows installation may name the owner reset script the
/// installation puts into its program folder (spec 2026-12-14 section 6.4: the reset is described in the nugget), and no other script.
/// </summary>
[TestFixture]
public partial class ShippedTextsNameNoScriptTests
{
    private static readonly string[] Languages = ["de", "en", "fr", "it"];

    private static readonly Dictionary<string, string[]> AllowedScriptsByNugget = new()
    {
        ["WindowsInstallation.md"] = ["Reset-AuditusOwner.ps1"],
    };

    [TestCaseSource(nameof(Languages))]
    public void No_text_of_the_ui_names_a_script(string language)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(language)));

        var offenders = document.RootElement.EnumerateObject()
            .Where(entry => entry.Value.ValueKind == JsonValueKind.String && ScriptName().IsMatch(entry.Value.GetString()!))
            .Select(entry => entry.Name)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_knowledge_nugget_names_a_script()
    {
        var offenders = RepositoryPaths.KnowledgeFiles()
            .Where(file => ScriptName().IsMatch(WithoutAllowedScripts(file)))
            .Select(Path.GetFileName)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Every_allowed_script_is_named_by_its_nugget_and_shipped_with_the_installation()
    {
        foreach (var (nugget, scripts) in AllowedScriptsByNugget)
        {
            var file = RepositoryPaths.KnowledgeFiles().Single(path => Path.GetFileName(path) == nugget);
            var text = File.ReadAllText(file);

            scripts.ShouldAllBe(script => text.Contains(script, StringComparison.Ordinal), nugget);
            scripts.ShouldAllBe(script => File.Exists(WindowsInstallScriptsGuardTests.ScriptPath(script)), nugget);
        }
    }

    [Test]
    public void No_playbook_names_a_script()
    {
        var offenders = RepositoryPaths.PlaybookFiles()
            .Where(file => ScriptName().IsMatch(File.ReadAllText(file)))
            .Select(Path.GetFileName)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("Start start-auditus.ps1 once", true)]
    [TestCase("run it with -MicrosoftEinrichten", true)]
    [TestCase("the script reset-password in the folder", true)]
    [TestCase("install.sh does it", true)]
    [TestCase("run setup.cmd or setup.bat", true)]
    [TestCase("Open www.sharepoint.com and sign in", false)]
    [TestCase("The cause is in Auditus' log", false)]
    public void The_rule_finds_script_names_and_nothing_else(string text, bool expected)
    {
        ScriptName().IsMatch(text).ShouldBe(expected);
    }

    private static string WithoutAllowedScripts(string file)
    {
        var text = File.ReadAllText(file);
        return AllowedScriptsByNugget.TryGetValue(Path.GetFileName(file), out var scripts)
            ? scripts.Aggregate(text, (current, script) => current.Replace(script, string.Empty, StringComparison.Ordinal))
            : text;
    }

    [GeneratedRegex(@"\.(ps1|sh|cmd|bat)\b|start-auditus|reset-password|-MicrosoftEinrichten", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScriptName();
}
