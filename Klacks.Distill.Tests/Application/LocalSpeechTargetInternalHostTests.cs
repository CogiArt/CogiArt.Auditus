// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Settings;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class LocalSpeechTargetInternalHostTests
{
    [Test]
    public void Spoken_replies_default_to_on_for_the_internal_speech_service_of_the_same_server()
    {
        var target = TestSpeechTarget.From(new SpeechServiceOptions
        {
            LocalSttUrl = "http://distill-stt:8000/", InternalServiceHost = "distill-stt", ApiKey = "k",
        });

        target.Resolve(null).SpokenReplies.ShouldBeTrue();
    }

    [Test]
    public void Spoken_replies_default_to_off_for_a_remote_https_speech_service()
    {
        var target = TestSpeechTarget.From(new SpeechServiceOptions
        {
            LocalSttUrl = "https://stt.example.org/", InternalServiceHost = "distill-stt", ApiKey = "k",
        });

        target.Resolve(null).SpokenReplies.ShouldBeFalse();
    }
}
