// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// The rule of the owner decision of L4: replacing the authenticator and taking new recovery codes need a current code of the
/// authenticator in use, except in a session opened with a recovery code (the phone is lost).
/// </summary>
public static class CurrentCodeRule
{
    /// <param name="owner">The owner row</param>
    /// <param name="sessionAuthMethod">How the session of the request was opened</param>
    public static bool Applies(OwnerAccount owner, OwnerAuthMethod sessionAuthMethod) =>
        owner.HasTotp && sessionAuthMethod != OwnerAuthMethod.PasswordRecoveryCode;
}