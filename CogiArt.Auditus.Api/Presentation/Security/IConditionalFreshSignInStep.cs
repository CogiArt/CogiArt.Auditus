// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>
/// Marks a route that asks for a fresh sign-in only for a change that sends content to a destination it does not reach now
/// (<see cref="AuditusHouseProofGate.NewDestinationRefusalAsync"/>).
/// </summary>
public interface IConditionalFreshSignInStep : IHouseProofStep;
