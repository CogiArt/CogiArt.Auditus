// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// One paired browser extension as the settings list shows it. It never carries the token, its hash or the bound extension origin.
/// </summary>
/// <param name="Id">The device id</param>
/// <param name="Name">The browser line the extension gave at pairing</param>
/// <param name="Label">The owner's name for the computer, null until given</param>
/// <param name="Os">The operating system the extension reported (a <c>chrome.runtime.PlatformOs</c> word), null when unknown</param>
/// <param name="Arch">The processor architecture the extension reported (a <c>chrome.runtime.PlatformArch</c> word), null when unknown</param>
/// <param name="CreatedUtc">When the extension was paired</param>
/// <param name="LastUsedUtc">When it last called the server, null when never; written at most once a minute</param>
/// <param name="RevokedUtc">When the owner revoked it, null while it is active</param>
/// <param name="ExtensionVersion">The last extension version it sent on a device request, null until one was seen</param>
/// <param name="ExtensionTooOld">Whether the device needs a newer extension: active, used, and its version is below the minimum or was
/// never seen</param>
public sealed record VaultDeviceSummary(
    Guid Id,
    string Name,
    string? Label,
    string? Os,
    string? Arch,
    DateTime CreatedUtc,
    DateTime? LastUsedUtc,
    DateTime? RevokedUtc,
    string? ExtensionVersion,
    bool ExtensionTooOld);
