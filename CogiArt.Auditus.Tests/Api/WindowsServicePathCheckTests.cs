// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Hosting;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

[TestFixture]
public class WindowsServicePathCheckTests
{
    private const string RelativeFolder = "relative-folder-value";

    private static readonly string AbsoluteFolder = Path.Combine(Path.GetTempPath(), "auditus-path-check");

    private static IConfiguration Configuration(string? value) =>
        new ConfigurationBuilder().AddInMemoryCollection(
            WindowsServicePathCheck.PathKeys.ToDictionary(key => key, _ => value)).Build();

    [Test]
    public void As_a_windows_service_every_relative_path_setting_and_a_relative_secrets_folder_are_named()
    {
        var problems = WindowsServicePathCheck.FindRelativePaths(Configuration(RelativeFolder), RelativeFolder, isWindowsService: true);

        problems.ShouldBe([.. WindowsServicePathCheck.PathKeys, WindowsServicePathCheck.SecretsDirectoryVariable]);
    }

    [Test]
    public void As_a_windows_service_absolute_and_missing_paths_pass()
    {
        WindowsServicePathCheck.FindRelativePaths(Configuration(AbsoluteFolder), AbsoluteFolder, isWindowsService: true).ShouldBeEmpty();
        WindowsServicePathCheck.FindRelativePaths(Configuration(null), null, isWindowsService: true).ShouldBeEmpty();
    }

    [Test]
    public void Outside_a_windows_service_relative_paths_stay_allowed()
    {
        WindowsServicePathCheck.FindRelativePaths(Configuration(RelativeFolder), RelativeFolder, isWindowsService: false).ShouldBeEmpty();
    }

    [Test]
    public void The_start_check_throws_with_the_names_and_never_the_values()
    {
        var exception = Should.Throw<InvalidOperationException>(
            () => WindowsServicePathCheck.ThrowIfRelative(Configuration(RelativeFolder), null, isWindowsService: true));

        exception.Message.ShouldContain(WindowsServicePathCheck.PathKeys[0]);
        exception.Message.ShouldNotContain(RelativeFolder);
    }

    [Test]
    public void The_checked_keys_are_the_settings_the_api_reads()
    {
        WindowsServicePathCheck.PathKeys.ShouldBe(
        [
            "Security:KeyRingPath",
            "Security:KeyRingCertificatePath",
            "Helpers:DataPath",
            "Auditus:Deployment:SetupCodePath",
        ]);
    }
}
