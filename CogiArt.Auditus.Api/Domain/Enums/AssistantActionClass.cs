// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// Whether an action runs at once or waits for the owner's confirmation.
/// </summary>
public enum AssistantActionClass
{
    Direct,
    Confirm,
}
