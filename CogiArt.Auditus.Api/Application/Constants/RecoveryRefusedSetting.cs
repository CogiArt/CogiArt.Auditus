// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Constants;

/// <summary>
/// One setting a session restricted to the recovery way may not change: the PUT route that changes it and the assistant actions that
/// change the same setting.
/// </summary>
/// <param name="PutRoute">The route pattern of the PUT, without a leading slash</param>
/// <param name="Actions">The assistant actions of the setting</param>
/// <param name="SwitchingOffAllowed">True for an on/off setting that such a session may still switch off, never on</param>
public sealed record RecoveryRefusedSetting(
    string PutRoute, IReadOnlyList<AssistantActionKind> Actions, bool SwitchingOffAllowed = false);
