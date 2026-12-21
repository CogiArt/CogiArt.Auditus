// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Enums;

/// <summary>
/// Where the owner gets the one-time setup code from: <see cref="Server"/> in the internet mode (the server command
/// <c>auditus-setup-link</c> shows the setup link), <see cref="StartMenu"/> in the local mode of the Windows installation (the Start menu
/// entry "Auditus" opens the setup with the code in the link).
/// </summary>
public enum SetupCodeSource
{
    Server = 0,
    StartMenu = 1,
}
