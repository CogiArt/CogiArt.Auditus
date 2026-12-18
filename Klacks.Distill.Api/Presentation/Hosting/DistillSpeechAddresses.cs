// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech;
using Klacks.Distill.Api.Application.Options;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Hands the speech addresses of <see cref="SpeechServiceOptions"/> to the speech area of the Klacks.Common library only after Distill's
/// own rules, because the library checks only their shape. The speech service address goes over only in the form Distill's endpoint
/// rule allows (<see cref="SpeechServiceOptions.NormalizedLocalSttUrl"/>); a refused one goes over empty, so both Distill's and the
/// library's start check fail and nothing is ever sent to it. The cleanup address goes over only when it is local
/// (<see cref="SpeechServiceOptions.NormalizedCleanupUrl"/>), because the transcript goes there unmasked; otherwise there is no cleanup
/// service. The key, the internal service host and the cleanup model go over as configured. The same key also opens the installation of
/// the speech models (the library's <see cref="KcSpeechOptions.InstallKey"/>), as Distill's own installer did: on the native server it is
/// the speech service's only key, a client key of the company server is refused there as before, and without a key (the owner's computer,
/// the Windows installation) the models are installed without one.
/// </summary>
public static class DistillSpeechAddresses
{
    /// <param name="source">The section <c>Distill:Speech</c></param>
    /// <param name="target">The speech options of the library</param>
    public static void Apply(SpeechServiceOptions source, KcSpeechOptions target)
    {
        target.LocalSttUrl = source.NormalizedLocalSttUrl ?? string.Empty;
        target.CleanupUrl = source.NormalizedCleanupUrl;
        target.CleanupModel = source.CleanupModel;
        target.ApiKey = source.ApiKey;
        target.InstallKey = source.HasApiKey ? source.ApiKey : null;
        target.InternalServiceHost = source.InternalServiceHost;
    }
}
