// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The answer of «Hilfsprogramm einspielen».
/// </summary>
/// <param name="Outcome">What the install ended with</param>
public sealed record SignalHelperInstallAnswer(SignalHelperInstallOutcome Outcome);
