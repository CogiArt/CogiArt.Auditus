// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Synthesis;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Distill's last word on what the voice of the Klacks.Common library may read: every pseudonym token becomes the withheld word of
/// the voice's language (<see cref="SpokenTokenFilter"/>, <see cref="SpokenWithheldWords"/>), so the voice never reads a token aloud.
/// </summary>
public sealed class DistillSpokenTextFilter : ISpokenTextFilter
{
    public string Filter(string text, string language) => SpokenTokenFilter.Replace(text, SpokenWithheldWords.For(language));
}
