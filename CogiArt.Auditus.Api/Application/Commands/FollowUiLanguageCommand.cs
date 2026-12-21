// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Reports the UI language so that new notes are written in it, unless the owner chose the note language himself. Answers whether the
/// note language now follows the UI language (false: the owner's own choice stays).
/// </summary>
/// <param name="UiLanguage">A checked short language code</param>
public sealed record FollowUiLanguageCommand(string UiLanguage) : IRequest<bool>;
