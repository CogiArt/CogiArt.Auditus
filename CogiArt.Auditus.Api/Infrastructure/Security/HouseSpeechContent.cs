// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.Security;

/// <summary>What Auditus reads of the speech section: the voice and nothing else.</summary>
/// <param name="ReplyVoice">The voice chosen in the shared settings</param>
public sealed record HouseSpeechContent(string? ReplyVoice);
