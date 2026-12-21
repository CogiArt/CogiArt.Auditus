// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Interfaces;
using CogiArt.Auditus.Api.Application.Services;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Infrastructure.Telegram;

/// <summary>
/// Creates the real Telegram connections: a <see cref="WTelegramConnection"/> over a new <see cref="ReadOnlyTelegramClient"/> with the
/// request's api_id, api_hash, session and purpose, and Auditus' product version (<see cref="ProductVersion.Current"/>) as the
/// app version. Singleton; creating connects nothing
/// (the client is built without network access, T0 results R2 and R7).
/// </summary>
/// <param name="pacer">Shared pacing of all connections</param>
/// <param name="logger">The connections' logger</param>
public sealed class WTelegramConnectionFactory(TelegramCallPacer pacer, ILogger<WTelegramConnection> logger) : ITelegramConnectionFactory
{
    internal static readonly string AppVersion = ProductVersion.Current;

    public ITelegramConnection Create(TelegramConnectionRequest request) =>
        new WTelegramConnection(
            request,
            pacer,
            logger,
            save => new ReadOnlyTelegramClient(
                new TelegramClientConfig(request.ApiId, request.ApiHash, AppVersion), request.Session, save, request.Purpose));
}
