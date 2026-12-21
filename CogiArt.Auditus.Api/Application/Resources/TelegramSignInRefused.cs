// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Resources;

/// <summary>
/// The 422 body of a refused sign-in step: Auditus' own kind, never Telegram's text.
/// </summary>
public sealed record TelegramSignInRefused(TelegramSignInRefusal Kind);
