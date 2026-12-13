// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The languages the web UI is shown in, the one list the server accepts for the owner's stored UI language. The web UI names the same
/// four in <c>ui-language.type.ts</c>; a mirror test keeps both equal. The notification languages are a list of their own
/// (<see cref="OwnerNotificationLanguages"/>), even while they hold the same codes.
/// </summary>
public static class UiLanguages
{
    public const string De = "de";
    public const string En = "en";
    public const string Fr = "fr";
    public const string It = "it";

    public static readonly IReadOnlyList<string> All = [De, En, Fr, It];

    public static bool IsAllowed(string? language) => language is not null && All.Contains(language, StringComparer.Ordinal);
}
