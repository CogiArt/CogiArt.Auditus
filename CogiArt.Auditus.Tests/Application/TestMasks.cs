// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant;
using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using NSubstitute;

namespace CogiArt.Auditus.Tests.Application;

/// <summary>The masks of the mail processing over a fixed list of known names.</summary>
internal static class TestMasks
{
    internal static PromptMaskSource Knowing(params string[] names)
    {
        var source = Substitute.For<IAssistantDictionarySource>();
        source.ListDictionaryValuesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new AssistantDictionaryValues(names, [], [], [], []));
        return new PromptMaskSource(new PseudonymDictionarySource(source));
    }
}
