// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

/// <summary>
/// Which rows of the sign-in log are events that matter: succeeded sign-ins (not the ones passed on by the shared sign-in),
/// changes to the ways in, connections of apps and changes about where data goes. Every kind of the enum stands in one of the
/// two lists, so a new kind has to be decided.
/// </summary>
[TestFixture]
public sealed class SignInEventImportanceTests
{
    private static readonly SignInEventKind[] Important =
    [
        SignInEventKind.SignIn, SignInEventKind.Setup, SignInEventKind.PasswordChange, SignInEventKind.SignInReset,
        SignInEventKind.TotpEnabled, SignInEventKind.TotpDisabled, SignInEventKind.RecoveryCodesRenewed, SignInEventKind.PasskeyAdded,
        SignInEventKind.PasskeyRemoved, SignInEventKind.NotificationRecipientChanged, SignInEventKind.NotificationRecipientRemoved,
        SignInEventKind.LlmProviderEndpointChanged, SignInEventKind.PendingChangesCancelled, SignInEventKind.PrivateDestinationsChanged,
        SignInEventKind.ChannelPluginsChanged, SignInEventKind.AppConnected, SignInEventKind.EmergencyLinkCreated,
        SignInEventKind.SignInHandedOver, SignInEventKind.SignInHandedOverAtStart, SignInEventKind.SignInTakenBack,
        SignInEventKind.ConnectedToHouse, SignInEventKind.HouseAiAddressChanged, SignInEventKind.HouseCredentialsChanged,
        SignInEventKind.HouseLinkEnded,
    ];

    private static readonly SignInEventKind[] Other =
    [
        SignInEventKind.SignOut, SignInEventKind.DeviceSignOut, SignInEventKind.SignOutEverywhere, SignInEventKind.AddressLocked,
        SignInEventKind.PasswordPathLocked, SignInEventKind.RecoveryPathLocked, SignInEventKind.PasswordChangeLocked,
        SignInEventKind.StepUp, SignInEventKind.StepUpLocked, SignInEventKind.SecondFactorRefused, SignInEventKind.LocksLifted,
        SignInEventKind.OwnSessionsKept, SignInEventKind.SignInMoveBegun, SignInEventKind.SignInMoveAborted,
        SignInEventKind.HouseUnreachable, SignInEventKind.HouseReachableAgain, SignInEventKind.HouseCredentialsNotNamed,
    ];

    private static readonly Func<SignInEvent, bool> Matters = SignInEventImportance.Matters.Compile();

    [Test]
    public void Every_kind_is_decided() => Important.Concat(Other).ShouldBe(Enum.GetValues<SignInEventKind>(), ignoreOrder: true);

    [Test]
    public void Exactly_the_succeeded_rows_of_the_listed_kinds_matter()
    {
        foreach (var kind in Enum.GetValues<SignInEventKind>())
        {
            Matters(Row(kind, SignInEventOutcome.Succeeded)).ShouldBe(Important.Contains(kind), kind.ToString());
        }
    }

    [TestCase(SignInEventOutcome.Failed)]
    [TestCase(SignInEventOutcome.Announced)]
    [TestCase(SignInEventOutcome.Reminder)]
    public void A_row_that_did_not_succeed_never_matters(SignInEventOutcome outcome)
    {
        foreach (var kind in Enum.GetValues<SignInEventKind>())
        {
            Matters(Row(kind, outcome)).ShouldBeFalse(kind.ToString());
        }
    }

    [TestCase(null, true)]
    [TestCase(OwnerAuthMethod.Password, true)]
    [TestCase(OwnerAuthMethod.PasswordTotp, true)]
    [TestCase(OwnerAuthMethod.PasswordRecoveryCode, true)]
    [TestCase(OwnerAuthMethod.Passkey, true)]
    [TestCase(OwnerAuthMethod.EmergencyLink, true)]
    [TestCase(OwnerAuthMethod.House, false)]
    public void A_sign_in_matters_unless_the_shared_sign_in_passed_it_on(OwnerAuthMethod? method, bool expected) =>
        Matters(Row(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, method)).ShouldBe(expected);

    private static SignInEvent Row(SignInEventKind kind, SignInEventOutcome outcome, OwnerAuthMethod? method = null) =>
        new() { Kind = kind, Outcome = outcome, Method = method };
}
