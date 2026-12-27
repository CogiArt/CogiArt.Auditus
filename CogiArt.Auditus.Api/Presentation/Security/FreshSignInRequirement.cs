// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Models;
using Microsoft.AspNetCore.Authorization;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// The requirement of the policy <see cref="PolicyName"/>: the session of the request was signed in at most
/// <see cref="OwnerSessionDefaults.FreshMinutes"/> minutes ago (<see cref="OwnerSession.IsFresh"/>), or renewed it since by the step-up
/// (<c>POST /api/session/step-up</c>, login design §4.1). The routes that require it are listed in <c>docs/api.md</c> ("Freshness"). A
/// signed-in request that fails it is answered 403 with <see cref="ResponseHeaderName"/> (<see cref="FreshSignInResultHandler"/>).
/// The stricter policy <see cref="PasskeyPolicyName"/> (<see cref="PasskeyOnly"/>) needs a passkey that proved the owner in this
/// session within the same time (a passkey sign-in or a passkey step-up, never a password, an authenticator or a recovery code); its 403
/// carries <see cref="PasskeyHeaderValue"/>, so the UI asks for the passkey only.
/// </summary>
/// <param name="passkeyOnly">True for the passkey-only freshness</param>
public sealed class FreshSignInRequirement(bool passkeyOnly = false) : IAuthorizationRequirement
{
    public const string PolicyName = "AuditusFreshSignIn";
    public const string PasskeyPolicyName = "AuditusFreshPasskey";
    public const string ResponseHeaderName = "X-Auditus-Fresh-Sign-In";

    /// <summary>The header and value by which the shared page is told to go to Auditus' own page; the same as the library's.</summary>
    public const string OwnPageHeaderName = "X-Kc-Fresh-Sign-In";

    public const string OwnPageHeaderValue = "own-page";
    public const string ResponseHeaderValue = "required";
    public const string PasskeyHeaderValue = "passkey";

    /// <summary>The value when the step is confirmed at the other app and that app does not answer (<see cref="AuditusHouseProofGate"/>).</summary>
    public const string HouseUnreachableHeaderValue = "house-unreachable";

    public bool PasskeyOnly { get; } = passkeyOnly;

    /// <summary>The value of <see cref="ResponseHeaderName"/> when this requirement fails.</summary>
    public string HeaderValue => PasskeyOnly ? PasskeyHeaderValue : ResponseHeaderValue;
}
