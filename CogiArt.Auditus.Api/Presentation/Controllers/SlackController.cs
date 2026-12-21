// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using System.Text;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Auditus.Api.Presentation.Controllers;

/// <summary>
/// Serves the Slack app manifest that the add dialog lets the user copy into Slack ("Create New App", "From a manifest"). Plain
/// UTF-8 text, needs the session like every route.
/// </summary>
/// <param name="mediator">Dispatches the query</param>
[ApiController]
[Route("api/slack")]
public sealed class SlackController(IMediator mediator) : ControllerBase
{
    [HttpGet("app-manifest")]
    public async Task<ContentResult> AppManifest(CancellationToken cancellationToken)
    {
        var manifest = await mediator.Send(new GetSlackAppManifestQuery(), cancellationToken);
        return Content(manifest, new MediaTypeHeaderValue(MediaTypeNames.Text.Plain) { Charset = Encoding.UTF8.WebName });
    }
}
