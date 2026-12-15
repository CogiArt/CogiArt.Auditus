// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.PluginKit;

/// <summary>
/// One entry of <c>Klacks.Distill.Plugins/packages/index.json</c>, the file the download page reads.
/// </summary>
/// <param name="Id">The plugin id</param>
/// <param name="Version">The version</param>
/// <param name="Sha256">The SHA-256 of the ZIP</param>
/// <param name="Size">The size of the ZIP in bytes</param>
/// <param name="Signed">True when the package carries a signature</param>
/// <param name="Download">The ZIP file name next to the index</param>
public sealed record PluginIndexEntry(string Id, string Version, string Sha256, long Size, bool Signed, string Download);
