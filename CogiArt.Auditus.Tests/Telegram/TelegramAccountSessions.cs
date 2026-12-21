// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Infrastructure.Telegram;
using Microsoft.Extensions.Logging.Abstractions;

namespace CogiArt.Auditus.Tests.Telegram;

/// <summary>
/// Builds a <see cref="TelegramAccountSession"/> over a <see cref="FakeTelegram"/> for handler tests, with its own session lock, flood
/// gate and the system clock unless the test hands in shared ones.
/// </summary>
internal static class TelegramAccountSessions
{
    internal static TelegramAccountSession Create(
        FakeTelegram world,
        ISourceAccountRepository accounts,
        IMailboxCredentialResolver credentials,
        ISecretProtector protector,
        ITelegramSessionLock? sessionLock = null,
        ITelegramFloodGate? floodGate = null,
        TimeProvider? timeProvider = null) =>
        new(
            accounts,
            credentials,
            new FakeTelegramConnectionFactory(world),
            sessionLock ?? new TelegramSessionLock(),
            floodGate ?? new TelegramFloodGate(),
            new TelegramSessionKeeper(accounts, protector, NullLogger<TelegramSessionKeeper>.Instance),
            timeProvider ?? TimeProvider.System,
            NullLogger<TelegramAccountSession>.Instance);
}
