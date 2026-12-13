// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The owner's display preferences (owner decision 2026-12-13): colour theme and UI language are stored on the server, so they follow
/// the owner on every device; the browser keeps only a copy for the sign-in page. GET answers both values, null while one was not
/// stored yet. PUT …/theme and PUT …/language each change their own value alone (204; 400 with the field key for a value outside the
/// lists of the web UI); the last change wins. A stored UI language makes the note language follow it unless the owner chose a note
/// language himself. A session restricted to the recovery way may change both, like every display choice; the route needs the owner
/// session and the request header like every route of this API.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/preferences")]
public sealed class PreferencesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<OwnerPreferencesSummary> Get(CancellationToken cancellationToken) =>
        mediator.Send(new GetOwnerPreferencesQuery(), cancellationToken);

    /// <response code="204">Stored.</response>
    /// <response code="400">Not a theme of the web UI; nothing was stored.</response>
    [HttpPut("theme")]
    public async Task<IActionResult> UpdateTheme([FromBody] OwnerThemeInput input, CancellationToken cancellationToken) =>
        await mediator.Send(new UpdateOwnerThemeCommand(input), cancellationToken)
            ? NoContent()
            : Refused(OwnerPreferenceErrorTexts.ThemeKey, OwnerPreferenceErrorTexts.ThemeNotAllowed);

    /// <response code="204">Stored; the note language follows unless the owner chose it himself.</response>
    /// <response code="400">Not a language of the web UI; nothing was stored.</response>
    [HttpPut("language")]
    public async Task<IActionResult> UpdateLanguage([FromBody] OwnerUiLanguageInput input, CancellationToken cancellationToken) =>
        await mediator.Send(new UpdateOwnerUiLanguageCommand(input), cancellationToken)
            ? NoContent()
            : Refused(OwnerPreferenceErrorTexts.LanguageKey, OwnerPreferenceErrorTexts.LanguageNotAllowed);

    private IActionResult Refused(string key, string text)
    {
        ModelState.AddModelError(key, text);
        return ValidationProblem(ModelState);
    }
}
