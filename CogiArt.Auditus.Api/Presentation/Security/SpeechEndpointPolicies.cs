// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Authorization;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Auditus' session rules for the speech endpoints of the CogiArt.Common library: the rules of their kind
/// (<see cref="KcEndpointKindPolicies"/>) and, for a PUT of <see cref="RecoveryRefusedSettings"/>, an unrestricted session on top. The
/// library lets a recovery session use these routes; the app's own policy on the endpoint is checked independently of that.
/// </summary>
public static class SpeechEndpointPolicies
{
    public static void Apply(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
    {
        KcEndpointKindPolicies.Apply(endpoint, kind);
        endpoint.Add(builder =>
        {
            if (builder is RouteEndpointBuilder route
                && route.Metadata.OfType<IHttpMethodMetadata>().Any(metadata => metadata.HttpMethods.Contains(HttpMethods.Put))
                && RecoveryRefusedSettings.RefusesPut(route.RoutePattern.RawText))
            {
                route.Metadata.Add(new AuthorizeAttribute(UnrestrictedSessionRequirement.SessionPolicyName));
            }
        });
    }
}
