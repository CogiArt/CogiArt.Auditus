// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The platform values a paired browser may report at pairing, exactly the words of <c>chrome.runtime.getPlatformInfo()</c>
/// (<c>PlatformOs</c> and <c>PlatformArch</c>, Chrome 120). They are the only platform data the server keeps about a browser; any other
/// value is stored as unknown. The database check of <c>vault_device.os</c> and <c>vault_device.arch</c> is built from these lists, so a
/// new value is a pending model change.
/// </summary>
public static class VaultDevicePlatforms
{
    public static IReadOnlyList<string> Os { get; } = ["win", "mac", "linux", "cros", "android", "openbsd", "fuchsia"];

    public static IReadOnlyList<string> Arch { get; } = ["x86-64", "x86-32", "arm64", "arm", "mips64", "mips", "riscv64"];

    /// <param name="os">The value the extension sent, or null</param>
    /// <returns>The value when it is listed, else null</returns>
    public static string? KnownOs(string? os) => Os.Contains(os, StringComparer.Ordinal) ? os : null;

    /// <param name="arch">The value the extension sent, or null</param>
    /// <returns>The value when it is listed, else null</returns>
    public static string? KnownArch(string? arch) => Arch.Contains(arch, StringComparer.Ordinal) ? arch : null;
}
