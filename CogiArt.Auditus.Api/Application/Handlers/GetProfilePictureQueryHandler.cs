// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Handlers;

/// <summary>
/// Reads the stored profile picture bytes.
/// </summary>
/// <param name="repository">Reads the single picture row</param>
public sealed class GetProfilePictureQueryHandler(IProfilePictureRepository repository) : IRequestHandler<GetProfilePictureQuery, byte[]?>
{
    public async Task<byte[]?> Handle(GetProfilePictureQuery request, CancellationToken cancellationToken) =>
        (await repository.FindAsync(cancellationToken))?.Content;
}
