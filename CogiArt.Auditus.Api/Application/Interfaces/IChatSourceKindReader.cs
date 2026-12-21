// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// A chat reader for exactly one source kind; the router picks it by <see cref="Kind"/>.
/// </summary>
public interface IChatSourceKindReader : IChatSourceReader
{
    SourceKind Kind { get; }
}
