// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Assistant.Resources;

/// <summary>
/// The open card that waits for a yes, without anything of its content.
/// </summary>
/// <param name="Kind">What it would change</param>
/// <param name="ExpiresUtc">Until when it waits</param>
public sealed record AssistantWaitingAction(AssistantActionKind Kind, DateTime ExpiresUtc);
