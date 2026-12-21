// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Removes an installed channel plugin that no account uses.
/// </summary>
/// <param name="PluginId">The plugin id</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record DeleteChannelPluginCommand(string PluginId, SignInDevice Device, Guid? SessionId) : IRequest<ChannelPluginRemoval>;
