// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>Gives the processing mode route the conditional step (<see cref="ProcessingModeFreshSignInFilter"/>).</summary>
public sealed class ProcessingModeFreshSignInAttribute() : TypeFilterAttribute(typeof(ProcessingModeFreshSignInFilter)),
    IConditionalFreshSignInStep;
