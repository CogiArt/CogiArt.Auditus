// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Speech.Settings;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Presentation.Hosting;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Builds the library's <see cref="LocalSpeechTarget"/> of a test from Distill's section <c>Distill:Speech</c>, handed over the way the
/// application does (<see cref="DistillSpeechAddresses"/>).
/// </summary>
internal static class TestSpeechTarget
{
    internal const string LocalAddress = "http://127.0.0.1:5095/";
    internal const string RemoteAddress = "https://stt.example.org/";

    internal static LocalSpeechTarget Create(string address = LocalAddress) => From(new SpeechServiceOptions { LocalSttUrl = address });

    /// <param name="speech">The section as configured</param>
    internal static LocalSpeechTarget From(SpeechServiceOptions speech)
    {
        var options = new KlacksCommonOptions();
        DistillSpeechAddresses.Apply(speech, options.Speech);
        return new LocalSpeechTarget(Options.Create(options));
    }
}
