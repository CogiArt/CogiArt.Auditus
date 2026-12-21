// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Hosting.WindowsServices;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Lets the API run as a Windows service without changing any other way it starts. The service control manager starts a service with
/// <c>C:\Windows\System32</c> as its working folder, so only then the content root (configuration files, <c>wwwroot</c>) becomes the
/// application folder; a start from a console, by systemd or by a test keeps the default (the working folder). The service lifetime
/// itself comes from <c>AddWindowsService</c>, which does nothing outside a Windows service.
/// </summary>
public static class WindowsServiceHosting
{
    /// <summary>The builder options for this start.</summary>
    /// <param name="args">The command line arguments of the process</param>
    /// <param name="isWindowsService">True when the process was started by the service control manager</param>
    /// <param name="applicationFolder">The folder of the application files, the content root of a service</param>
    public static WebApplicationOptions CreateOptions(string[] args, bool isWindowsService, string applicationFolder) => new()
    {
        Args = args,
        ContentRootPath = isWindowsService ? applicationFolder : null,
    };

    public static bool IsWindowsService() => WindowsServiceHelpers.IsWindowsService();
}
