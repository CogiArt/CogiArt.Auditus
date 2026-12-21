// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Switches an installed channel plugin on or off; answers false when no plugin has the id.
/// </summary>
/// <param name="PluginId">The plugin id</param>
/// <param name="Enabled">True to switch it on</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record SetChannelPluginEnabledCommand(string PluginId, bool Enabled, SignInDevice Device, Guid? SessionId) : IRequest<bool>;
