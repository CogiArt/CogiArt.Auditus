// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// What a row of the sign-in log records, from a closed list (login design §9). <c>SignInReset</c> is written by the server script
/// <c>reset-password.ps1</c>, which lifts every lock. <c>SecondFactorRefused</c> is a sign-in whose password was right and whose
/// authenticator or recovery code was wrong (the answer to the caller does not tell the two apart, the owner's log does).
/// <c>TotpEnabled</c> covers a first set-up and a replacement, <c>StepUp</c> the renewal of the freshness of a session, <c>StepUpLocked</c>
/// the lock of its counter. <c>PasskeyAdded</c> and <c>PasskeyRemoved</c> record the registration and removal of a passkey (a passkey sign-in is a <c>SignIn</c> with the method <c>Passkey</c>), <c>LocksLifted</c> the lifting of every lock of the brake by the owner after a passkey step-up. <c>NotificationRecipientChanged</c> and <c>NotificationRecipientRemoved</c> record that the bot or the chat of the owner's notifications was replaced or removed (written before the change, so the alert still reaches the old recipient). <c>LlmProviderEndpointChanged</c> records an AI provider added with its own address or an address of a provider changed: the notes are sent there from then on. <c>PendingChangesCancelled</c> records that a sign-in the restriction of the recovery way does not cover (or the owner in such a session) cancelled the announced changes, removed the passkeys still in their wait and ended the restricted sessions. Stored as a small integer: append new values at the end, never renumber (the reset
/// script writes the number of <c>SignInReset</c>).
/// <c>PrivateDestinationsChanged</c> records that the list of approved private destinations of the internet mode was changed (an
/// entry added, changed or removed). <c>ChannelPluginsChanged</c> records that a channel plugin was installed, updated, switched on or
/// off, or removed: foreign code that reads messages. <c>AppConnected</c> records that another app connected with a link code and
/// pulls the AI providers with their keys from then on. <c>OwnSessionsKept</c> records that the owner signed out everywhere at the app
/// that handles the sign-in, again within a day, and the own sessions here stayed open. <c>EmergencyLinkCreated</c> records that
/// root created a link that opens this app once while that other app cannot; its use is a <c>SignIn</c> with the method
/// <c>EmergencyLink</c>. <c>SignInMoveBegun</c> and <c>SignInMoveAborted</c> record that root began to move
/// the sign-in to another app and ended that without a change, <c>SignInHandedOver</c> that the other app handles it from then on,
/// <c>SignInHandedOverAtStart</c> the same step done by the start because of the marker file, and <c>SignInTakenBack</c> that root took the
/// sign-in back and removed the owner.
/// The kinds from <c>ConnectedToHouse</c> to <c>HouseCredentialsNotNamed</c> are the library's notices about the connection with the app
/// that handles the sign-in, logged when the notice is stored (<see cref="Services.SignInNoticeRows"/>): root connected this app with it
/// (<c>ConnectedToHouse</c>), it moved an AI service to another address (<c>HouseAiAddressChanged</c>), the owner's credentials there
/// changed or the owner signed out everywhere there (<c>HouseCredentialsChanged</c>), it has not answered for about an hour
/// (<c>HouseUnreachable</c>) or answers again (<c>HouseReachableAgain</c>), the connection was ended there (<c>HouseLinkEnded</c>), or it
/// no longer says whether the credentials changed (<c>HouseCredentialsNotNamed</c>).
/// </summary>
public enum SignInEventKind : short
{
    SignIn = 0,
    Setup = 1,
    PasswordChange = 2,
    SignOut = 3,
    DeviceSignOut = 4,
    SignOutEverywhere = 5,
    AddressLocked = 6,
    PasswordPathLocked = 7,
    RecoveryPathLocked = 8,
    PasswordChangeLocked = 9,
    SignInReset = 10,
    TotpEnabled = 11,
    TotpDisabled = 12,
    RecoveryCodesRenewed = 13,
    StepUp = 14,
    StepUpLocked = 15,
    SecondFactorRefused = 16,
    PasskeyAdded = 17,
    PasskeyRemoved = 18,
    LocksLifted = 19,
    NotificationRecipientChanged = 20,
    NotificationRecipientRemoved = 21,
    LlmProviderEndpointChanged = 22,
    PendingChangesCancelled = 23,
    PrivateDestinationsChanged = 24,
    ChannelPluginsChanged = 25,
    AppConnected = 26,
    OwnSessionsKept = 27,
    EmergencyLinkCreated = 28,
    SignInMoveBegun = 29,
    SignInMoveAborted = 30,
    SignInHandedOver = 31,
    SignInHandedOverAtStart = 32,
    SignInTakenBack = 33,
    ConnectedToHouse = 34,
    HouseAiAddressChanged = 35,
    HouseCredentialsChanged = 36,
    HouseUnreachable = 37,
    HouseReachableAgain = 38,
    HouseLinkEnded = 39,
    HouseCredentialsNotNamed = 40,
}
