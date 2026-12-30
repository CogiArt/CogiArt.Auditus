// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// What started the change of an entry: the assistant, an undo, or saving on a settings page. The numbers are stored in the audit table and never change.
/// </summary>
public enum AssistantActionOrigin
{
    Direct = 1,
    ConfirmIcon = 2,
    ConfirmMessage = 3,
    Undo = 4,
    SettingsPage = 5,
}
