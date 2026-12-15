// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The product version of the running build (<see cref="ProductVersion.Current"/>), for the signed-in owner only: a caller without a
/// session gets 401 like on every other route, so the version never helps a stranger pick an attack. An installer or updater that
/// only needs to know whether the API is up asks the anonymous <c>/health</c>.
/// </summary>
[ApiController]
[Route("api/version")]
public sealed class VersionController : ControllerBase
{
    [HttpGet]
    public ProductVersionResource Get() => new(ProductVersion.Current);
}
