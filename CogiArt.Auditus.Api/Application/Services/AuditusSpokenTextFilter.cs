// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Auditus.Api.Application.Constants;

namespace CogiArt.Auditus.Api.Application.Services;

/// <summary>
/// Auditus' last word on what the voice of the CogiArt.Common library may read: every pseudonym token becomes the withheld word of
/// the voice's language (<see cref="SpokenTokenFilter"/>, <see cref="SpokenWithheldWords"/>), so the voice never reads a token aloud.
/// </summary>
public sealed class AuditusSpokenTextFilter : ISpokenTextFilter
{
    public string Filter(string text, string language) => SpokenTokenFilter.Replace(text, SpokenWithheldWords.For(language));
}
