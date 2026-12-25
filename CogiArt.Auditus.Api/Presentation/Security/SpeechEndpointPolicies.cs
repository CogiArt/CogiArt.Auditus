// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech;
using Microsoft.AspNetCore.Authorization;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Auditus' session rules for the speech endpoints of the CogiArt.Common library: the rules of their kind
/// (<see cref="KcEndpointKindPolicies"/>) and, for a PUT of <see cref="RecoveryRefusedSettings"/>, an unrestricted session on top, or
/// <see cref="SwitchingOffOnlyFilter"/> where a restricted session may switch the setting off. The library lets a recovery session use
/// these routes; the app's own policy and filter on the endpoint are checked independently of that. The PUT of the speech settings takes
/// the proof step (<see cref="SpeechHouseProofFilter"/>). Starting the installation of speech models needs an unrestricted session too:
/// the library closes it to a restricted one by a check that reads its own sessions, it starts a large download, and choosing the model
/// is refused to such a session already.
/// </summary>
public static class SpeechEndpointPolicies
{
    public static void Apply(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
    {
        KcEndpointKindPolicies.Apply(endpoint, kind);
        endpoint.Add(builder =>
        {
            if (builder is not RouteEndpointBuilder route)
            {
                return;
            }

            if (string.Equals(route.RoutePattern.RawText?.TrimStart('/'), SpeechRoutes.ModelsInstall, StringComparison.Ordinal))
            {
                route.Metadata.Add(new AuthorizeAttribute(UnrestrictedSessionRequirement.SessionPolicyName));
                return;
            }

            if (!route.Metadata.OfType<IHttpMethodMetadata>().Any(metadata => metadata.HttpMethods.Contains(HttpMethods.Put)))
            {
                return;
            }

            if (string.Equals(route.RoutePattern.RawText?.TrimStart('/'), SpeechRoutes.Settings, StringComparison.Ordinal))
            {
                route.Metadata.Add(new HouseProofStepMetadata());
                route.FilterFactories.Add((_, next) => context => SpeechHouseProofFilter.SettingsAsync(context, next));
            }

            if (RecoveryRefusedSettings.RefusesPut(route.RoutePattern.RawText))
            {
                route.Metadata.Add(new AuthorizeAttribute(UnrestrictedSessionRequirement.SessionPolicyName));
            }
            else if (RecoveryRefusedSettings.AllowsOnlySwitchingOff(route.RoutePattern.RawText))
            {
                route.FilterFactories.Add((_, next) => context => SwitchingOffOnlyFilter.InvokeAsync(context, next));
            }
        });
    }
}
