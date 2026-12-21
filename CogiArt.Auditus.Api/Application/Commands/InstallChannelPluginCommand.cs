// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Infrastructure.Mediator;

namespace CogiArt.Auditus.Api.Application.Commands;

/// <summary>
/// Installs or updates a channel plugin from exactly the previewed bytes.
/// </summary>
/// <param name="Package">The ZIP bytes</param>
/// <param name="Sha256">The hex SHA-256 the preview answered</param>
/// <param name="InstalledSha256">The hash of the installed package the preview compared with, or null when none was installed</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record InstallChannelPluginCommand(byte[] Package, string Sha256, string? InstalledSha256, SignInDevice Device, Guid? SessionId)
    : IRequest<ChannelPluginInstallOutcome>;
