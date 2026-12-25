// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech;
using CogiArt.Auditus.Api.Application.Options;

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// Hands the speech addresses of <see cref="SpeechServiceOptions"/> to the speech area of the CogiArt.Common library only after Auditus'
/// own rules, because the library checks only their shape. The speech service address goes over only in the form Auditus' endpoint
/// rule allows (<see cref="SpeechServiceOptions.NormalizedLocalSttUrl"/>); a refused one goes over empty, so both Auditus' and the
/// library's start check fail and nothing is ever sent to it. The cleanup address goes over only when it is local
/// (<see cref="SpeechServiceOptions.NormalizedCleanupUrl"/>), because the transcript goes there unmasked; otherwise there is no cleanup
/// service. The key, the internal service host and the cleanup model go over as configured. No model is downloaded without the owner's
/// yes (the library's <see cref="KcSpeechOptions.AutoInstallModels"/> stays off). The same key also opens the requested installation of
/// the speech models (the library's <see cref="KcSpeechOptions.InstallKey"/>), as Auditus' own installer did: on the native server it is
/// the speech service's only key, a client key of the company server is refused there as before, and without a key (the owner's computer,
/// the Windows installation) a requested installation goes without one.
/// </summary>
public static class AuditusSpeechAddresses
{
    /// <param name="source">The section <c>Auditus:Speech</c></param>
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
