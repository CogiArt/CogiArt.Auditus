// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Greeting;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Tells which first setup step a fresh installation still lacks, for the welcome of the start greeting, or that the channel setup guide still has open kinds to remind of.
/// </summary>
public interface IStartGreetingFirstStepReader
{
    Task<StartGreetingFirstStep> ReadAsync(CancellationToken cancellationToken);
}
