// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// <c>RELEASE_COMMANDS</c> in <c>deploy/app.conf</c> fits the command lines the program calls: the server scripts run a switch only
/// when its set is listed, and a program asked a switch it does not handle starts as a server.
/// </summary>
[TestFixture]
public class ReleaseCommandListGuardTests
{
    [Test]
    public void The_release_names_exactly_the_command_sets_the_program_handles()
    {
        var appConf = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", "app.conf"));
        var sources = RepositoryPaths.ApiSourceFiles().Select(File.ReadAllText).ToList();

        KcReleaseCommandList.Problems(appConf, sources).ShouldBeEmpty();
    }
}
