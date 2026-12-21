// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// The one place that derives from <see cref="ISetupCodeGate.Source"/> whether the first setup needs the one-time setup code (internet
/// mode, or the local mode of the Windows installation with <c>RequireSetupCode</c>).
/// </summary>
public static class SetupCodeGateExtensions
{
    extension(ISetupCodeGate gate)
    {
        /// <summary>True when the first setup needs the code.</summary>
        public bool IsRequired => gate.Source is not null;
    }
}
