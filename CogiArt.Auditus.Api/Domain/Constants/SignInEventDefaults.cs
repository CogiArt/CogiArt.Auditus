// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The sign-in log keeps a row <see cref="RetentionDays"/> days (owner decision F9, with the full address); the sweep of the log and of
/// the stale brake rows runs every <see cref="SweepIntervalHours"/> hours. Apart from its pages, the log answers the newest
/// <see cref="MaxImportantShown"/> events that matter.
/// </summary>
public static class SignInEventDefaults
{
    public const int RetentionDays = 180;
    public const int SweepIntervalHours = 6;
    public const int MaxImportantShown = 50;
}
