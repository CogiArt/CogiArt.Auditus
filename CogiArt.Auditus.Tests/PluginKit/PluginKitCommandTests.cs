// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Infrastructure.ChannelPlugins;
using CogiArt.Auditus.PluginKit.Cli;
using CogiArt.Auditus.Tests.ChannelPlugins;
using CogiArt.Auditus.PluginKit.Cli.Live;
using CogiArt.Auditus.PluginKit.Cli.Packaging;
using Shouldly;

namespace CogiArt.Auditus.Tests.PluginKit;

/// <summary>
/// The command-line tool: fixed exit codes, the refusal words of the server, secrets that are never accepted as an argument, and a
/// signature that the server's own verification accepts.
/// </summary>
[TestFixture]
public class PluginKitCommandTests
{
    private const string SecretValue = "ghp_not-a-real-token-1234567890";

    private string _folder = string.Empty;

    [SetUp]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "auditus-plugin-kit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task Validate_of_a_committed_package_prints_the_access_and_exits_zero()
    {
        var committed = PluginPackageCatalogue.Index().Single(entry => entry.Id == "hacker-news");

        var (code, output, _) = await Run("validate", PluginPackageCatalogue.ZipOf(committed));

        code.ShouldBe(ExitCodes.Ok);
        output.ShouldContain("hacker-news.firebaseio.com");
        output.Contains("Not signed", StringComparison.Ordinal).ShouldBe(!committed.Signed);
    }

    [Test]
    public async Task Validate_of_a_post_route_shows_why_auditus_cannot_prove_that_it_only_reads()
    {
        var zip = Path.Combine(_folder, "post.zip");
        await File.WriteAllBytesAsync(zip, PluginZip.Valid());

        var (code, output, _) = await Run("validate", zip);

        code.ShouldBe(ExitCodes.Ok);
        output.ShouldContain("Auditus cannot prove that this only reads");
        output.ShouldContain("The API reads by POST");
    }

    [TestCase("export function check(ctx) { return ; \n", "does not parse")]
    [TestCase("export function check(ctx) { return String.raw`plain`; }\n", "line 1")]
    [TestCase("export function check(ctx) { return `one ${1}`; }\n", "line 1")]
    [TestCase("export function check(ctx) { return 1; }\nexport function read(ctx) { return `a ${ctx.nowUtc}${1}${2}${3}${4}${5}${6}${7}${8}${9}${10}${11}${12}${13}${14}${15}${16}${17}`; }\n", "line 2")]
    public async Task A_script_the_server_refuses_is_explained_and_the_kit_build_is_named(string script, string expected)
    {
        var zip = Path.Combine(_folder, "script.zip");
        var entries = PluginZip.ValidEntries();
        entries["plugin.js"] = System.Text.Encoding.UTF8.GetBytes(script);
        await File.WriteAllBytesAsync(zip, PluginZip.Build(entries));

        var (code, _, error) = await Run("validate", zip);

        code.ShouldBe(ExitCodes.PackageRefused);
        error.ShouldContain("scriptInvalid");
        error.ShouldContain(expected);
    }

    [Test]
    public async Task A_package_the_server_refuses_exits_three_with_the_refusal_word()
    {
        var zip = Path.Combine(_folder, "bad.zip");
        var entries = PluginZip.ValidEntries();
        entries["extra.txt"] = [1];
        await File.WriteAllBytesAsync(zip, PluginZip.Build(entries));

        var (code, _, error) = await Run("validate", zip);

        code.ShouldBe(ExitCodes.PackageRefused);
        error.ShouldContain("unknownEntry");
    }

    [Test]
    public async Task A_secret_field_given_as_an_argument_is_refused_without_printing_it()
    {
        var (code, output, error) = await Run("run", PluginPackageCatalogue.ZipOf(PluginPackageCatalogue.Index().Single(entry => entry.Id == "github")), "--live", "check", "--set", "token=" + SecretValue);

        code.ShouldBe(ExitCodes.SecretProblem);
        (output + error).ShouldNotContain(SecretValue);
        error.ShouldContain("AUDITUS_PLUGIN_SECRET_TOKEN");
    }

    [Test]
    public async Task An_unknown_option_is_refused_by_name_only()
    {
        var (code, output, error) = await Run("run", "x.zip", "--token", SecretValue);

        code.ShouldBe(ExitCodes.Usage);
        (output + error).ShouldNotContain(SecretValue);
    }

    [Test]
    public async Task Replay_of_all_recordings_through_the_tool_exits_zero_and_a_broken_one_exits_one()
    {
        var zip = PluginPackageCatalogue.ZipOf(PluginPackageCatalogue.Index().Single(entry => entry.Id == "github"));
        var recordings = Path.Combine(PluginPackageCatalogue.SourceOf("github"), "recordings");
        var broken = Path.Combine(_folder, "broken.json");
        await File.WriteAllTextAsync(broken, (await File.ReadAllTextAsync(Path.Combine(recordings, "check-found.json"))).Replace("\"userId\"", "\"userIdX\""));

        var good = await Run("run", zip, "--replay", recordings);
        var bad = await Run("run", zip, "--replay", broken);

        good.Code.ShouldBe(ExitCodes.Ok);
        good.Output.ShouldContain("17 recording(s): 17 passed");
        bad.Code.ShouldBe(ExitCodes.Differences);
        bad.Output.ShouldContain("FAIL");
    }

    [Test]
    public async Task A_signed_package_is_accepted_by_the_servers_own_verification_and_a_change_breaks_it()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var keyFile = Path.Combine(_folder, "key.pem");
        await File.WriteAllTextAsync(keyFile, key.ExportPkcs8PrivateKeyPem());
        var zip = Path.Combine(_folder, "signed.zip");
        File.Copy(PluginPackageCatalogue.ZipOf(PluginPackageCatalogue.Index().Single(entry => entry.Id == "hacker-news")), zip);

        var (code, _, _) = await Run("sign", zip, "--key", keyFile);

        code.ShouldBe(ExitCodes.Ok);
        var signed = await File.ReadAllBytesAsync(zip);
        new PluginPackageReader(key.ExportSubjectPublicKeyInfo(), new PluginScriptShape()).Read(signed).Package!.IsSigned.ShouldBeTrue();
        var entries = PackageFiles.ReadZip(signed);
        entries["README.md"] = [.. entries["README.md"], (byte)'x'];
        new PluginPackageReader(key.ExportSubjectPublicKeyInfo(), new PluginScriptShape()).Read(StoredZipWriter.Build(entries)).Refusal.ShouldBe(PluginPackageRefusal.SignatureInvalid);
    }

    [Test]
    public async Task New_creates_a_project_with_the_id_set()
    {
        var (code, _, _) = await Run("new", "my-channel", "--out", _folder);

        code.ShouldBe(ExitCodes.Ok);
        File.ReadAllText(Path.Combine(_folder, "my-channel", "manifest.json")).ShouldContain("\"id\": \"my-channel\"");
        File.Exists(Path.Combine(_folder, "my-channel", "src", "plugin.ts")).ShouldBeTrue();
        Directory.Exists(Path.Combine(_folder, "my-channel", "node_modules")).ShouldBeFalse();
        (await Run("new", "my-channel", "--out", _folder)).Code.ShouldBe(ExitCodes.FileProblem);
        (await Run("new", "Bad_Id", "--out", _folder)).Code.ShouldBe(ExitCodes.Usage);
    }

    private static async Task<(int Code, string Output, string Error)> Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = await PluginKitProgram.RunAsync(args, new CliConsole(output, error, inputRedirected: true, promptSecret: null), CancellationToken.None);
        return (code, output.ToString(), error.ToString());
    }
}
