// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <param name="Result">The kind of outcome</param>
/// <param name="Started">The user-facing part of the sign-in, only when it started</param>
public sealed record StartMicrosoftSignInOutcome(StartMicrosoftSignInResult Result, MicrosoftSignInStarted? Started);
