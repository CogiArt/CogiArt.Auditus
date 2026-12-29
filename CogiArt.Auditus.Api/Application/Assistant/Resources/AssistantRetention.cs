// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Assistant.Resources;

/// <summary>How long a message of the thread is kept.</summary>
/// <param name="Days">The days in force; null while they are not known</param>
public sealed record AssistantRetention(int? Days);
