// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

public enum CreatePluginAccountResult
{
    Created = 0,
    Invalid = 1,
    PluginMissing = 2,
    AlreadyExists = 3,
    CredentialRefused = 4,
    RateLimited = 5,
    Unavailable = 6,
}
