// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Domain.Enums;
using Microsoft.Extensions.Options;

namespace CogiArt.Auditus.Api.Infrastructure.Vault;

/// <summary>
/// The packed vault extensions of this installation: the configured folder, resolved against the content root when it is relative,
/// plus the fixed file name of the browser family, as long as a file lies there. The folder comes from the configuration and the file
/// name from <see cref="VaultExtensionOptions.FileNameOf"/>, never from a request.
/// </summary>
/// <param name="options">The section <c>Auditus:VaultExtension</c></param>
/// <param name="environment">Gives the content root a relative folder is resolved against</param>
public sealed class VaultExtensionPackage(IOptions<VaultExtensionOptions> options, IHostEnvironment environment) : IVaultExtensionPackage
{
    public string? FindPath(VaultExtensionTarget target)
    {
        var folder = options.Value.Folder;
        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }

        var path = Path.GetFullPath(Path.Combine(folder, VaultExtensionOptions.FileNameOf(target)), environment.ContentRootPath);
        return File.Exists(path) ? path : null;
    }
}
