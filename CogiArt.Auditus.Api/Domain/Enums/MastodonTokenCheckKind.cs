// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

public enum MastodonTokenCheckKind
{
    Valid = 0,
    Refused = 1,
    MissingScopes = 2,
    WritableToken = 3,
    RateLimited = 4,
    Unavailable = 5,
}
