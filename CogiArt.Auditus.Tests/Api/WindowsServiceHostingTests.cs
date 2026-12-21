// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Presentation.Hosting;
using Shouldly;

namespace CogiArt.Auditus.Tests.Api;

[TestFixture]
public class WindowsServiceHostingTests
{
    private const string AppFolder = @"C:\Program Files\CogiArtAuditus\app\";
    private static readonly string[] Arguments = ["--Logging:LogLevel:Default=Warning"];

    [Test]
    public void As_a_windows_service_the_content_root_is_the_application_folder()
    {
        var options = WindowsServiceHosting.CreateOptions(Arguments, isWindowsService: true, AppFolder);

        options.ContentRootPath.ShouldBe(AppFolder);
        options.Args.ShouldBe(Arguments);
    }

    [Test]
    public void Outside_a_windows_service_the_content_root_stays_the_default()
    {
        var options = WindowsServiceHosting.CreateOptions(Arguments, isWindowsService: false, AppFolder);

        options.ContentRootPath.ShouldBeNull();
        options.Args.ShouldBe(Arguments);
    }

    [Test]
    public void A_test_run_is_not_a_windows_service()
    {
        WindowsServiceHosting.IsWindowsService().ShouldBeFalse();
    }
}
