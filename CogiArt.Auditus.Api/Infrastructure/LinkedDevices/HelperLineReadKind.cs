// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.LinkedDevices;

public enum HelperLineReadKind
{
    Line = 0,
    End = 1,
    TooLong = 2,
    NotUtf8 = 3,
}
