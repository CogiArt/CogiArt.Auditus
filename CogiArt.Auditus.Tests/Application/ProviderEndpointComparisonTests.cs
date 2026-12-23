// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>Only an http or https address names a host that two providers can share.</summary>
[TestFixture]
public class ProviderEndpointComparisonTests
{
    [TestCase("https://api.groq.com/openai/v1/", "api.groq.com")]
    [TestCase(" http://litellm:4000/v1 ", "litellm")]
    [TestCase("//api.groq.com/openai/v1", null)]
    [TestCase("file://api.groq.com/v1", null)]
    [TestCase("ftp://api.groq.com/v1", null)]
    [TestCase("not a url", null)]
    public void The_host_of_an_endpoint(string baseUrl, string? expected) =>
        ProviderEndpointComparison.HostOf(baseUrl).ShouldBe(expected);
}
