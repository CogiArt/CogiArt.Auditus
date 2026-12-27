// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>Gives the model switch route the conditional step (<see cref="ModelSwitchOnFreshSignInFilter"/>).</summary>
public sealed class ModelSwitchOnFreshSignInAttribute() : TypeFilterAttribute(typeof(ModelSwitchOnFreshSignInFilter)),
    IConditionalFreshSignInStep;
