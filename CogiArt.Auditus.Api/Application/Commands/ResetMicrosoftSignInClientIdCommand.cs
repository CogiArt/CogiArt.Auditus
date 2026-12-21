// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Removes the owner's own Microsoft application id, so the configured id applies again at once.
/// </summary>
public sealed record ResetMicrosoftSignInClientIdCommand : IRequest<bool>;
