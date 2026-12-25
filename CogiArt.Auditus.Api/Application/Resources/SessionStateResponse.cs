// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// What the sign-in page needs before anything else: whether an owner exists and whether this request carries a valid session; for a
/// signed-in session also whether a profile picture is stored.
/// </summary>
/// <param name="State">Setup still open, signed out or signed in</param>
/// <param name="PasswordMinLength">Shortest allowed owner password</param>
/// <param name="PasswordMaxLength">Longest allowed owner password</param>
/// <param name="HasProfilePicture">True only for a signed-in session while a picture is stored; always false otherwise</param>
/// <param name="ProfilePictureVersion">The stored picture's time in Unix milliseconds, so the UI can ask for a new copy when it
/// changes; null without a picture and always null without a signed-in session</param>
/// <param name="SetupCodeRequired">True only while the setup is open and needs the one-time code (the internet mode, or the local mode of
/// the Windows installation): the setup must name it</param>
/// <param name="SecondFactorRequired">True when the sign-in needs an authenticator or recovery code with the password (the owner has an
/// authenticator, or the internet mode), and while the setup of the internet mode is open (it sets up the authenticator); false for a
/// signed-in session</param>
/// <param name="PasskeysEnabled">True in the internet mode, the only mode with passkeys (WebAuthn takes no IP address as its host); the UI
/// offers passkeys only then</param>
/// <param name="SetupCodeSource">Where the owner gets the setup code from while the setup is open and needs it (the server command in the
/// internet mode, the Start menu in the local mode of the Windows installation); null otherwise</param>
/// <param name="SignInAtHouse">True once the sign-in was handed over to another app: the sign-in page leads there and offers no
/// password</param>
/// <param name="DerivedSession">True only for a signed-in session that came from a sign-in at another app</param>
/// <param name="SignedInVia"><c>EmergencyLink</c> for a signed-in session of an emergency link; otherwise null</param>
public sealed record SessionStateResponse(
    SessionState State,
    int PasswordMinLength,
    int PasswordMaxLength,
    bool HasProfilePicture,
    long? ProfilePictureVersion,
    bool SetupCodeRequired,
    bool SecondFactorRequired,
    bool PasskeysEnabled,
    SetupCodeSource? SetupCodeSource,
    bool SignInAtHouse,
    bool DerivedSession,
    string? SignedInVia = null);
