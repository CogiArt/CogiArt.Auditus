// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Domain.Services;

/// <summary>
/// Which rows of the sign-in log are listed apart as the events that matter: succeeded sign-ins (not the ones passed on by the
/// shared sign-in), the setup and changes to the ways in (also who handles the sign-in), connections of apps, emergency links,
/// changes about where data goes (notification recipient, addresses of AI providers, private destinations, channel plugins) and
/// the notices that the shared sign-in was connected, changed an AI address or credentials, or ended the connection.
/// </summary>
public static class SignInEventImportance
{
    private static readonly SignInEventKind[] Kinds =
    [
        SignInEventKind.Setup,
        SignInEventKind.PasswordChange,
        SignInEventKind.SignInReset,
        SignInEventKind.TotpEnabled,
        SignInEventKind.TotpDisabled,
        SignInEventKind.RecoveryCodesRenewed,
        SignInEventKind.PasskeyAdded,
        SignInEventKind.PasskeyRemoved,
        SignInEventKind.NotificationRecipientChanged,
        SignInEventKind.NotificationRecipientRemoved,
        SignInEventKind.LlmProviderEndpointChanged,
        SignInEventKind.PendingChangesCancelled,
        SignInEventKind.PrivateDestinationsChanged,
        SignInEventKind.ChannelPluginsChanged,
        SignInEventKind.AppConnected,
        SignInEventKind.EmergencyLinkCreated,
        SignInEventKind.SignInHandedOver,
        SignInEventKind.SignInHandedOverAtStart,
        SignInEventKind.SignInTakenBack,
        SignInEventKind.ConnectedToHouse,
        SignInEventKind.HouseAiAddressChanged,
        SignInEventKind.HouseCredentialsChanged,
        SignInEventKind.HouseLinkEnded,
    ];

    /// <summary>Whether a row matters (for a query that filters in the database).</summary>
    public static Expression<Func<SignInEvent, bool>> Matters { get; } = entry =>
        entry.Outcome == SignInEventOutcome.Succeeded
        && ((entry.Kind == SignInEventKind.SignIn && entry.Method != OwnerAuthMethod.House) || Kinds.Contains(entry.Kind));
}
