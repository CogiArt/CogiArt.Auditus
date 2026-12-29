// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The last valid answer of the house about how long conversations are kept, at most one row. The library alone reads and writes
/// its bytes. It is apart from anything that is deleted with another setting and outlives a disconnect.
/// </summary>
public class KeptConversationRetention
{
    public int Id { get; set; }

    public byte[] Content { get; set; } = [];
}
