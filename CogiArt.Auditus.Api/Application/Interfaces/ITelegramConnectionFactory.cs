// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Creates a Telegram connection (not yet connected) for one purpose. Creating does not reach the network.
/// </summary>
public interface ITelegramConnectionFactory
{
    ITelegramConnection Create(TelegramConnectionRequest request);
}
