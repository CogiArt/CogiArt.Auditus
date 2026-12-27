// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>Goes back to the own providers and deletes what was taken over.</summary>
public sealed record UseOwnAiCommand(SignInDevice Device, Guid? SessionId) : IRequest<bool>;
