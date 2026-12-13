// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the owner's UI language and lets the note language follow it unless the owner chose a note language himself. Answers whether
/// it was stored (false: not one of the UI languages).
/// </summary>
/// <param name="Input">The chosen UI language</param>
public sealed record UpdateOwnerUiLanguageCommand(OwnerUiLanguageInput Input) : IRequest<bool>;
