// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.Versioning;
using CogiArt.Auditus.Api.Infrastructure.LinkedDevices;
using CogiArt.Auditus.Tests.LinkedDevices;
using Shouldly;

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// Linux only (the build machine skips it): a child that ignores stdin end is killed with its process tree when the process is
/// disposed.
/// </summary>
[TestFixture]
[Platform(Include = "Linux")]
[UnsupportedOSPlatform("windows")]
public class UnixProcessLauncherTests
{
    [Test]
    public async Task The_child_is_killed_with_its_process_tree_on_linux()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"auditus-unix-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        FakeHelperExecutable.WriteScenario(folder, "ignoreEof");
        var process = new HelperProcessLauncher().Start(new HelperLaunchRequest(
            FakeHelperExecutable.Path, folder, FakeHelperEnvironment.Allowed()));
        var pid = process.ProcessId;
        process.StandardInput.Close();
        await Task.Delay(TimeSpan.FromSeconds(1));

        process.SignalTerminate();
        await process.DisposeAsync();

        var watcher = Process.GetProcesses().FirstOrDefault(candidate => candidate.Id == pid);
        (watcher is null || watcher.HasExited).ShouldBeTrue();
        Directory.Delete(folder, recursive: true);
    }
}
