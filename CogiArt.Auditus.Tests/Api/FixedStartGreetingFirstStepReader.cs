// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Greeting;
using CogiArt.Auditus.Api.Application.Interfaces;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// Answers the first setup step a test chose, so a greeting test with a scripted model is not turned into the welcome.
/// </summary>
internal sealed class FixedStartGreetingFirstStepReader : IStartGreetingFirstStepReader
{
    internal StartGreetingFirstStep Step { get; set; } = StartGreetingFirstStep.None;

    public Task<StartGreetingFirstStep> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Step);
}
