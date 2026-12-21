// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

public enum RenewSlackTokenResult
{
    Renewed = 0,
    UnknownAccount = 1,
    NotSlackAccount = 2,
    TokenRefused = 3,
    MissingScopes = 4,
    WrongAccount = 5,
    RateLimited = 6,
    SlackUnavailable = 7,
}
