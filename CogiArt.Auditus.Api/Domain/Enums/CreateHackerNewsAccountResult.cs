// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

public enum CreateHackerNewsAccountResult
{
    Created = 0,
    InvalidUserName = 1,
    InvalidName = 2,
    UserNotFound = 3,
    AlreadyExists = 4,
    ServerUnavailable = 5,
}
