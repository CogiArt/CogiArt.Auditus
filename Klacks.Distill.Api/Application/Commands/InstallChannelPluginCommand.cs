// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Installs or updates a channel plugin from exactly the previewed bytes.
/// </summary>
/// <param name="Package">The ZIP bytes</param>
/// <param name="Sha256">The hex SHA-256 the preview answered</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record InstallChannelPluginCommand(byte[] Package, string Sha256, SignInDevice Device, Guid? SessionId)
    : IRequest<ChannelPluginInstallOutcome>;
