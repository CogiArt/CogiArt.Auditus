// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

public enum ChangeMailboxConnectionResult
{
    Tested = 0,
    UnknownAccount = 1,
    NotPasswordAccount = 2,
    AlreadyExists = 3,
    MicrosoftHost = 4,
    PasswordRequired = 5,
}
