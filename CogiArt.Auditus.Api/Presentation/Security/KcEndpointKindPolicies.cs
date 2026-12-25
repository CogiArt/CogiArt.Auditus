// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Attaches Auditus' session rules to an endpoint of the CogiArt.Common library by its <see cref="KcEndpointKind"/>, the same rules a
/// Auditus controller route of that kind carries: <see cref="KcEndpointKind.Read"/> and <see cref="KcEndpointKind.Write"/> need the
/// owner session (the default policy, set on the endpoint itself so it does not depend on the fallback policy) and the request header
/// is checked by the request guard, as on every route of this API; <see cref="KcEndpointKind.SecretWrite"/> needs an unrestricted session with a fresh sign-in
/// (<see cref="UnrestrictedSessionRequirement.PolicyName"/>), <see cref="KcEndpointKind.Destructive"/> an unrestricted session
/// (<see cref="UnrestrictedSessionRequirement.SessionPolicyName"/>). A kind this version does not know gets the strictest policy.
/// A route the library marks as needing the owner's proof at the other app also takes the proof step
/// (<see cref="HouseProofEndpointFilter"/>): the library's own check of that mark reads its own sessions and does nothing here. For the
/// same reason every route refuses the session of an emergency link where the library closes it (<see cref="EmergencyLinkRouteFilter"/>).
/// The installation of speech models is the one marked route without the step: it sends nothing new out of the installation.
/// </summary>
public static class KcEndpointKindPolicies
{
    /// <summary>Whether the library closes this route to the session of an emergency link.</summary>
    /// <param name="endpoint">An endpoint of the application</param>
    public static bool ClosedToEmergencyLink(Endpoint endpoint) => KcRecoveryRestriction.ClosedToEmergencyLink([endpoint]).Count > 0;

    // The library marks the installation of speech models, but it only loads offered models into the local speech service, and choosing
    // such a model takes no proof either (SpeechHouseProofFilter).
    private static bool SendsNothingNew(EndpointBuilder builder) =>
        builder is RouteEndpointBuilder route
        && string.Equals(route.RoutePattern.RawText?.TrimStart('/'), SpeechRoutes.ModelsInstall, StringComparison.Ordinal);

    public static void Apply(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
    {
        endpoint.Add(builder =>
        {
            builder.Metadata.Add(new EmergencyLinkRouteMetadata());
            builder.FilterFactories.Add((_, next) => context => EmergencyLinkRouteFilter.InvokeAsync(context, next));
            if (builder.Metadata.OfType<KcProvenAtHouseMetadata>().Any() && !SendsNothingNew(builder))
            {
                builder.Metadata.Add(new HouseProofStepMetadata());
                builder.FilterFactories.Add((_, next) => context => HouseProofEndpointFilter.InvokeAsync(context, next));
            }
        });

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
