// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// The one-time setup code of the internet mode and of the local mode of the Windows installation (<c>RequireSetupCode</c>): while no
/// owner exists, the first setup must name it. In the local mode without that setting no code is ever required, issued or written.
/// </summary>
public interface ISetupCodeGate
{
    /// <summary>Where the owner gets the code from; null when no code is required (<see cref="SetupCodeGateExtensions"/> derives
    /// <c>IsRequired</c> from it).</summary>
    SetupCodeSource? Source { get; }

    /// <summary>
    /// Keeps a valid code that is still in the code file (so a restart keeps the setup link), otherwise makes a new code and writes
    /// it to the code file only (the log says where the setup link comes from, never the code); a new code becomes valid only after the file
    /// was written, so a failed write throws and keeps the previous state. Does nothing when no code is required.
    /// </summary>
    void Issue();

    /// <summary>
    /// Replaces a code older than <c>SetupCodeRules.MaxAgeDays</c> with a new one (written to the code file first); a younger code
    /// stays. Called when the session state is read, so the server command that shows the setup link always finds the current code.
    /// Does nothing when no code is required or none is issued.
    /// </summary>
    void RenewIfExpired();

    /// <summary>
    /// Compares a candidate with the current code in constant time, after replacing an expired code (so an expired code is refused).
    /// A wrong or missing candidate is counted; after the limit every check is blocked for a while, also the right code. Without an
    /// issued code every candidate is refused.
    /// </summary>
    SetupCodeVerdict Verify(string? candidate);

    /// <summary>
    /// Forgets the code and deletes the code file (and its temporary file), after the owner was created or at a start with an owner. Does nothing when no code is required and never throws: a
    /// file that cannot be deleted is logged.
    /// </summary>
    void Retire();
}
