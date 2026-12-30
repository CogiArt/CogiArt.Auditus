// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Speech;
using Microsoft.AspNetCore.Authorization;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Auditus' session rules for the speech endpoints of the CogiArt.Common library: the rules of their kind
/// (<see cref="KcEndpointKindPolicies"/>) and, for a PUT of <see cref="RecoveryRefusedSettings"/>, an unrestricted session on top, or
/// <see cref="SwitchingOffOnlyFilter"/> where a restricted session may switch the setting off. The library lets a recovery session use
/// these routes; the app's own policy and filter on the endpoint are checked independently of that. The PUT of the speech settings takes
/// the proof step (<see cref="SpeechHouseProofFilter"/>) and is taken from Auditus' own page only, and it changes no voice while the shared one applies (<see cref="SharedVoiceFilter"/>). Starting the installation of speech models needs an unrestricted session too:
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

            if (Is(route, SpeechRoutes.ModelsInstall))
            {
                route.Metadata.Add(new AuthorizeAttribute(UnrestrictedSessionRequirement.SessionPolicyName));
                return;
            }

            // The library marks this route for the owner's proof only after the rules of its kind have run, so the step is set here.
            if (Takes(route, HttpMethods.Post) && Is(route, SpeechRoutes.CloudConsent))
            {
                route.Metadata.Add(new HouseProofStepMetadata());
                route.FilterFactories.Add((_, next) => context => HouseProofEndpointFilter.InvokeAsync(context, next));
                return;
            }

            if (!Takes(route, HttpMethods.Put))
            {
                return;
            }

            if (Is(route, SpeechRoutes.Settings))
            {
                // The choice of the voice and engine is made on Auditus' own page; the switch for reading aloud has its own route.
                route.Metadata.Add(new KcWriteAttribute(KcWriteKind.OwnPage));
                route.Metadata.Add(new ConditionalFreshSignInStepMetadata());
                route.FilterFactories.Add((_, next) => context => SharedVoiceFilter.InvokeAsync(context, next));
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

    private static bool Is(RouteEndpointBuilder route, string path) =>
        string.Equals(route.RoutePattern.RawText?.TrimStart('/'), path, StringComparison.Ordinal);

    private static bool Takes(RouteEndpointBuilder route, string method) =>
        route.Metadata.OfType<IHttpMethodMetadata>().Any(metadata => metadata.HttpMethods.Contains(method));
}
