// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Tests.Api;

/// <summary>
/// The Telegram connection factory of every API test that does not bring its own fake: it refuses to create a connection, so no test
/// can ever reach Telegram through the real wrapper.
/// </summary>
internal sealed class UnreachableTelegramConnectionFactory : ITelegramConnectionFactory
{
    public ITelegramConnection Create(TelegramConnectionRequest request) =>
        throw new InvalidOperationException("Telegram is never reached from a test.");
}
