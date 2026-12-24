// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// What the beginning of a move needs to know from outside the database, read before the owner row is locked.
/// </summary>
/// <param name="AuthenticatorRequired">Whether the installation runs in the internet mode, whose owner needs the authenticator app</param>
/// <param name="ConnectionStands">Whether the connection to the app that takes the sign-in over is paired and answered as valid</param>
/// <param name="MarkerPresent">Whether the marker file exists in any form</param>
public sealed record OwnerMoveConditions(bool AuthenticatorRequired, bool ConnectionStands, bool MarkerPresent);
