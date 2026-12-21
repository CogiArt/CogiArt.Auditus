// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.Infrastructure;

/// <summary>
/// The names of the two named HTTP clients the speech area of the CogiArt.Common library registers (README section 8; the library's
/// constants are internal). A test host replaces their primary handler under these names; a wrong name would leave the real handler
/// in place and the tests that expect the fake service would fail.
/// </summary>
internal static class SpeechClientNames
{
    internal const string LocalStt = "local-stt";
    internal const string LocalCleanup = "local-cleanup";
}
