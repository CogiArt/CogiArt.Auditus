// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// The requirement that the session of the request is not restricted to the recovery way (signed in with a recovery code, or with a
/// passkey still in its wait). It guards the changes that would outlast a cancel of that way or that cancel it: the notification
/// recipient, MCP access, AI provider addresses, lifting the locks and the cancel itself. The policy <see cref="PolicyName"/> needs it
/// together with a fresh sign-in; the passkey policy needs it too. Deleting a source account or an AI provider and choosing the default
/// model carry it as well. The policy <see cref="SessionPolicyName"/> needs it alone (owner
/// decision 2026-12-06): it guards what a stranger on the recovery way could destroy or redirect without a step-up being sensible,
/// such as deleting an AI model, an MCP token, the assistant history or the profile picture, replacing an
/// account password, a processing mode or a token, renewing the sign-in of an existing account (Microsoft also for the open
/// links, Telegram, Discourse, Misskey, a linked-device re-link), ending a linked device, the alert language and the name of a passkey. Since 2026-12-24 it also guards changing the reading
/// schedule, the briefing, the speech settings, switching spoken replies on (<see cref="SwitchingOffOnlyFilter"/>) and the profile picture (decided by the project lead 2026-12-24, owner
/// informed). Normal work
/// (notes, display names, icons) stays open; <c>UnrestrictedRouteGuardTests</c> keeps every other write route on a justified list. A restricted session is answered 403 with
/// <see cref="ResponseHeaderName"/> = <see cref="ResponseHeaderValue"/> (<see cref="FreshSignInResultHandler"/>), never with the
/// fresh-sign-in mark, because no step-up lifts the restriction. The same answer goes to a missing confirmation in a session that can
/// never be confirmed (<c>SessionConfirmation</c>).
/// </summary>
public sealed class UnrestrictedSessionRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "AuditusUnrestrictedFreshSignIn";
    public const string SessionPolicyName = "AuditusUnrestrictedSession";
    public const string ResponseHeaderName = "X-Auditus-Restricted";
    public const string ResponseHeaderValue = "recovery";
}
