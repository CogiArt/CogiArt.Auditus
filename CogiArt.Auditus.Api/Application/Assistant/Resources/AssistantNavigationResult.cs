// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Assistant.Resources;

/// <summary>
/// The answer of the navigation skill to the model: which add dialog Auditus opens, and the fixed reminder that the owner types his
/// data there himself.
/// </summary>
/// <param name="Kind">The kind whose add dialog opens</param>
/// <param name="Note">A fixed English sentence written by Auditus</param>
public sealed record AssistantNavigationResult(SourceKind Kind, string Note);
