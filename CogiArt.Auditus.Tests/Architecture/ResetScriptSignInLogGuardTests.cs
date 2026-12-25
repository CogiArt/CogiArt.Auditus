// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;
using Shouldly;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// The server script <c>reset-password.ps1</c> writes its row of the sign-in log in SQL, with the numbers of the closed lists spelled
/// out; they must stay the numbers of the enums, and the script must lift every lock of the brake in the same transaction that removes
/// the owner. Removing the owner row takes every way in with it: the authenticator lives in that row, and the recovery codes, passkeys and
/// sessions belong to it with a cascading foreign key (proven on the database by <c>OwnerSecondFactorRepositoryTests</c>). The
/// command line reset (<c>OwnerReset</c>, Linux server) must run the same statements. Both delete the waiting link codes by a statement of
/// their own before the one that revokes (the race itself is proven by <c>OwnerResetRaceTests</c>).
/// </summary>
[TestFixture]
public class ResetScriptSignInLogGuardTests
{
    private const string ScriptsFolder = "scripts";
    private const string ScriptName = "reset-password.ps1";
    private const string OwnerResetFolder = "Infrastructure/Persistence";
    private const string OwnerResetFile = "OwnerReset.cs";
    private const string DerivedSessionEndingFolder = "Infrastructure/Repositories";
    private const string DerivedSessionEndingFile = "DerivedSessionEnding.cs";
    private const string EndedStatement =
        "WITH ended AS (DELETE FROM app_sign_in_session RETURNING link_id, attempt_id, kind, protected_reference)";

    [Test]
    public void The_reset_script_writes_the_enum_numbers_and_lifts_the_locks_with_the_owner()
    {
        var script = File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, ScriptsFolder, ScriptName));

        script.ShouldContain($"$signInResetKind = {(short)SignInEventKind.SignInReset}");
        script.ShouldContain($"$succeededOutcome = {(short)SignInEventOutcome.Succeeded}");
        script.ShouldContain($"$unknownPlatform = {(short)DevicePlatform.Unknown}");
        script.ShouldContain($"$otherBrowser = {(short)DeviceBrowser.Other}");
        script.ShouldContain("WITH removed AS (DELETE FROM owner_account WHERE own_door_mark IS NULL RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1)");
        script.ShouldContain("INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser)");
    }

    [Test]
    public void Both_resets_delete_the_waiting_codes_in_a_statement_before_they_revoke()
    {
        var script = File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, ScriptsFolder, ScriptName));
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerResetFolder, OwnerResetFile));

        foreach (var statement in new[] { script, source })
        {
            var delete = statement.IndexOf("DELETE FROM app_link_client WHERE state = 'Waiting'", StringComparison.Ordinal);
            var revoke = statement.IndexOf("UPDATE app_link_client SET state = 'Revoked', revoked_utc = ", StringComparison.Ordinal);
            delete.ShouldBeGreaterThanOrEqualTo(0);
            revoke.ShouldBeGreaterThan(delete);
            statement.ShouldNotContain("AS (DELETE FROM app_link_client");
        }
    }

    [Test]
    public void The_command_line_reset_runs_the_same_statement_as_the_script()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerResetFolder, OwnerResetFile));

        source.ShouldContain("WITH removed AS (DELETE FROM owner_account WHERE own_door_mark IS NULL RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1)");
        source.ShouldContain("INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser)");
        source.ShouldContain("(short)SignInEventKind.SignInReset");
        source.ShouldContain("(short)SignInEventOutcome.Succeeded");
        source.ShouldContain("(short)DevicePlatform.Unknown");
        source.ShouldContain("(short)DeviceBrowser.Other");
    }

    [Test]
    public void Both_resets_turn_the_rows_of_derived_sessions_into_sign_offs_before_the_owner_goes()
    {
        var script = File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, ScriptsFolder, ScriptName));
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerResetFolder, OwnerResetFile));

        var signOff = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), DerivedSessionEndingFolder, DerivedSessionEndingFile));

        foreach (var (statement, ending) in new[] { (script, EndedStatement), (source, "context.SignOffDerivedSessionsAsync(occurredUtc, cancellationToken)") })
        {
            var ended = statement.IndexOf(ending, StringComparison.Ordinal);
            ended.ShouldBeGreaterThanOrEqualTo(0);
            statement.IndexOf("DELETE FROM owner_account", StringComparison.Ordinal).ShouldBeGreaterThan(ended);
        }

        foreach (var statement in new[] { script, signOff })
        {
            statement.ShouldContain(EndedStatement);
            statement.ShouldContain("INSERT INTO app_sign_in_sign_off (id, link_id, attempt_id, kind, protected_reference, created_utc)");
            statement.ShouldContain("SELECT gen_random_uuid(), link_id, attempt_id, kind, protected_reference, ");
        }
    }

    [Test]
    public void Both_resets_end_the_emergency_links_and_leave_the_connection_to_the_other_app()
    {
        var script = File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, ScriptsFolder, ScriptName));
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerResetFolder, OwnerResetFile));

        script.ShouldContain("UPDATE emergency_link SET invalidated_utc = now() WHERE invalidated_utc IS NULL; ");
        source.ShouldContain("context.EndEmergencyLinksAsync(occurredUtc, cancellationToken)");
        script.ShouldNotContain("app_link_source");
        source.ShouldNotContain("app_link_source");
        source.ShouldNotContain("AppLinkSource");
    }

    [Test]
    public void Both_resets_refuse_a_mark_other_than_the_house()
    {
        var script = File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, ScriptsFolder, ScriptName));
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerResetFolder, OwnerResetFile));

        script.ShouldContain($"own_door_mark <> ''{OwnDoorMarks.AtHouse}''");
        source.ShouldContain("OwnDoorMarks.AtHouse");
    }
}
