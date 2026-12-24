// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Persistence;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// <c>deploy/install-release.sh</c> ends the derived sessions by the stored number of their sign-in method; that number and the table
/// are the ones of the code.
/// </summary>
[TestFixture]
public partial class DerivedSessionScriptGuardTests
{
    [GeneratedRegex(@"UPDATE public\.(\w+) SET [\s\S]*?\bauth_method = (\d+)\b")]
    private static partial Regex Update();

    [Test]
    public void The_script_ends_the_sessions_of_the_method_the_code_stores()
    {
        var update = Update().Matches(InstallReleaseScript.DerivedSessionsSql()).ShouldHaveSingleItem();

        update.Groups[1].Value.ShouldBe(OwnerSessionCheckConstraints.Table);
        update.Groups[2].Value.ShouldBe(((short)OwnerAuthMethod.House).ToString(CultureInfo.InvariantCulture));
    }
}
