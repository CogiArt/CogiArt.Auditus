// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Auditus.Api.Application.Assistant.Greeting;

/// <summary>
/// The body of a start greeting request. The string form shows nothing of it.
/// </summary>
/// <param name="Language">The language of the owner's interface: de, en, fr or it</param>
public sealed record StartGreetingRequest(string? Language)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
