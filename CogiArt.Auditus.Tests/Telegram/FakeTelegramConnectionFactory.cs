// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Tests.Telegram;

/// <summary>
/// Creates <see cref="FakeTelegramConnection"/>s over one <see cref="FakeTelegram"/> and records every request (purpose, session,
/// preview, self id).
/// </summary>
internal sealed class FakeTelegramConnectionFactory(FakeTelegram world) : ITelegramConnectionFactory
{
    internal FakeTelegram World { get; } = world;

    public ITelegramConnection Create(TelegramConnectionRequest request)
    {
        World.Requests.Add(request);
        return new FakeTelegramConnection(World, request);
    }
}
