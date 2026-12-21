// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Hosting;

/// <summary>
/// The ways Auditus is installed, as far as the library's hosting steps are concerned (<see cref="AuditusHostingProfile"/>).
/// </summary>
public enum AuditusHostingSetup
{
    LocalComputer = 0,
    LocalNetwork = 1,
    CompanyServer = 2,
    NativeServer = 3,
}
