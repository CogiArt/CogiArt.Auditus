// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Tests.Architecture;

namespace CogiArt.Auditus.Tests.Contract;

/// <summary>
/// Paths of the published helper contract (<c>docs/helper-contract</c> of the repository).
/// </summary>
internal static class ContractFiles
{
    private const string DocsFolder = "docs";
    private const string ContractFolder = "helper-contract";
    private const string FixturesFolder = "fixtures";
    private const string InvalidFolder = "invalid";

    internal static string Root => Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, DocsFolder, ContractFolder);

    internal static string Fixtures => Path.Combine(Root, FixturesFolder);

    internal static string Invalid => Path.Combine(Root, InvalidFolder);

    internal static string AuditusToHelperSchema => Path.Combine(Root, "auditus-to-helper.schema.json");

    internal static string HelperToAuditusSchema => Path.Combine(Root, "helper-to-auditus.schema.json");

    internal static string IdKeyVectors => Path.Combine(Root, "id-key-vectors.json");

    internal static string ContractDocument => Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, DocsFolder, "helper-contract.md");
}
