// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Assistant.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Queries;

/// <summary>
/// Asks for the audit of the assistant's actions within the retention time, newest first.
/// </summary>
public sealed record ListAssistantActionsQuery : IRequest<IReadOnlyList<AssistantActionLogItem>>;
