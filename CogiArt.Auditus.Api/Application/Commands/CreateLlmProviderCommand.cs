// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <param name="Input">The new provider</param>
/// <param name="Device">The device and address of the request, for the sign-in log when the provider brings its own endpoint</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record CreateLlmProviderCommand(LlmProviderCreateInput Input, SignInDevice Device, Guid? SessionId)
    : IRequest<CreateLlmProviderResult>;
