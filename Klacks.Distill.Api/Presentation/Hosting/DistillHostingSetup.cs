// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// The ways Distill is installed, as far as the library's hosting steps are concerned (<see cref="DistillHostingProfile"/>).
/// </summary>
public enum DistillHostingSetup
{
    LocalComputer = 0,
    LocalNetwork = 1,
    CompanyServer = 2,
    NativeServer = 3,
}
