// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Presentation.Hosting;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>
/// Builds the library's <see cref="LocalSpeechTarget"/> of a test from Auditus' section <c>Auditus:Speech</c>, handed over the way the
/// application does (<see cref="AuditusSpeechAddresses"/>).
/// </summary>
internal static class TestSpeechTarget
{
    internal const string LocalAddress = "http://127.0.0.1:5095/";
    internal const string RemoteAddress = "https://stt.example.org/";

    internal static LocalSpeechTarget Create(string address = LocalAddress) => From(new SpeechServiceOptions { LocalSttUrl = address });

    /// <param name="speech">The section as configured</param>
    internal static LocalSpeechTarget From(SpeechServiceOptions speech)
    {
        var options = new CogiArtCommonOptions();
        AuditusSpeechAddresses.Apply(speech, options.Speech);
        return new LocalSpeechTarget(Options.Create(options));
    }
}
