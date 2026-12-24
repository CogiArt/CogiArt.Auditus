// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>What the move commands use outside the database.</summary>
/// <param name="Output">Receives the answer</param>
/// <param name="Error">Receives refusals and failures</param>
/// <param name="IsOutputPipe">Whether standard output is a pipe</param>
/// <param name="OpenOutput">Opens standard output for the message of the export</param>
/// <param name="MarkerPath">The marker file; null where this platform has none</param>
public sealed record OwnerMoveSurroundings(
    TextWriter Output, TextWriter Error, Func<bool> IsOutputPipe, Func<Stream> OpenOutput, string? MarkerPath);
