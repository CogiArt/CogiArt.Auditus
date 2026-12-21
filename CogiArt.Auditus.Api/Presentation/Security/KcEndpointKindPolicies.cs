// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Attaches Auditus' session rules to an endpoint of the CogiArt.Common library by its <see cref="KcEndpointKind"/>, the same rules a
/// Auditus controller route of that kind carries: <see cref="KcEndpointKind.Read"/> and <see cref="KcEndpointKind.Write"/> need the
/// owner session (the default policy, set on the endpoint itself so it does not depend on the fallback policy) and the request header
/// is checked by the request guard, as on every route of this API; <see cref="KcEndpointKind.SecretWrite"/> needs an unrestricted session with a fresh sign-in
/// (<see cref="UnrestrictedSessionRequirement.PolicyName"/>), <see cref="KcEndpointKind.Destructive"/> an unrestricted session
/// (<see cref="UnrestrictedSessionRequirement.SessionPolicyName"/>). A kind this version does not know gets the strictest policy.
/// </summary>
public static class KcEndpointKindPolicies
{
    public static void Apply(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
    {
        switch (kind)
        {
            case KcEndpointKind.Read:
            case KcEndpointKind.Write:
                endpoint.RequireAuthorization();
                return;
            case KcEndpointKind.Destructive:
                endpoint.RequireAuthorization(UnrestrictedSessionRequirement.SessionPolicyName);
                return;
            default:
                endpoint.RequireAuthorization(UnrestrictedSessionRequirement.PolicyName);
                return;
        }
    }
}
