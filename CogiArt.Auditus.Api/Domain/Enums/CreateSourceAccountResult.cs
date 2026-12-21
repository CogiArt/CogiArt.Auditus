// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

public enum CreateSourceAccountResult
{
    Created = 0,
    AlreadyExists = 1,
    InvalidName = 2,
}
