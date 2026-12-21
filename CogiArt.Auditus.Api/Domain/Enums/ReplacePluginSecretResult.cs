// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

public enum ReplacePluginSecretResult
{
    Replaced = 0,
    UnknownAccount = 1,
    NotPluginAccount = 2,
    Invalid = 3,
    PluginMissing = 4,
    WrongUser = 5,
    CredentialRefused = 6,
    RateLimited = 7,
    Unavailable = 8,
}
