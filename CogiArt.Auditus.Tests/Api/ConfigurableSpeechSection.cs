// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>The speech section of the other app as a test sets it.</summary>
internal sealed class ConfigurableSpeechSection : IAppLinkSectionSource
{
    internal byte[] Content { get; set; } = [];

    public string Section => AppLinkProtocol.SpeechSection;

    public Task<byte[]?> ReadAsync(CancellationToken cancellationToken) => Task.FromResult<byte[]?>(Content);
}
