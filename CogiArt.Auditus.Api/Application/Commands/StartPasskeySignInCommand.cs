// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Starts a passkey sign-in without a user name (internet mode, anonymous): new options with a challenge, kept for one answer.
/// </summary>
public sealed record StartPasskeySignInCommand : IRequest<PasskeyOutcome>;
