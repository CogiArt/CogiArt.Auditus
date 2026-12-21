// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Services;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

[TestFixture]
public class LocalSpeechTargetInternalHostTests
{
    [Test]
    public void Spoken_replies_default_to_on_for_the_internal_speech_service_of_the_same_server()
    {
        var target = TestSpeechTarget.From(new SpeechServiceOptions
        {
            LocalSttUrl = "http://auditus-stt:8000/", InternalServiceHost = "auditus-stt", ApiKey = "k",
        });

        target.Resolve(null).SpokenReplies.ShouldBeTrue();
    }

    [Test]
    public void Spoken_replies_default_to_off_for_a_remote_https_speech_service()
    {
        var target = TestSpeechTarget.From(new SpeechServiceOptions
        {
            LocalSttUrl = "https://stt.example.org/", InternalServiceHost = "auditus-stt", ApiKey = "k",
        });

        target.Resolve(null).SpokenReplies.ShouldBeFalse();
    }
}
