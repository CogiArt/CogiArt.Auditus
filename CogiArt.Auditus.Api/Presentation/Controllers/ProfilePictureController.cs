// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Constants;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Auditus.Api.Presentation.Controllers;

/// <summary>
/// The owner's profile picture. GET answers the stored JPEG bytes (404 when none), PUT replaces it with the raw request body
/// (<c>image/jpeg</c> only, otherwise 415; 400 unless the bytes pass <see cref="Application.Services.ProfilePictureContent"/>), DELETE
/// removes it (204 also when none is stored). A body over <see cref="ProfilePictureRules.MaxBytes"/> is refused with 413 before it is
/// read; the body is also never read beyond that limit. The bytes are never logged. Replacing and removing need an unrestricted session.
/// </summary>
/// <param name="mediator">Dispatches the commands and the query</param>
[ApiController]
[Route("api/profile/picture")]
public sealed class ProfilePictureController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var content = await mediator.Send(new GetProfilePictureQuery(), cancellationToken);
        if (content is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = ProfilePictureResponse.CacheControl;
        Response.Headers.ContentDisposition = ProfilePictureResponse.ContentDisposition;
        return File(content, ProfilePictureRules.MediaType);
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut]
    [KcWrite(KcWriteKind.OwnPage)]
    [RequestSizeLimit(ProfilePictureRules.MaxBytes)]
    public async Task<IActionResult> Replace(CancellationToken cancellationToken)
    {
        if (!IsJpegContentType(Request.ContentType))
        {
            return StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        var content = await ReadBodyAsync(cancellationToken);
        if (content is null)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        return await mediator.Send(new SaveProfilePictureCommand(content), cancellationToken) ? NoContent() : BadRequest();
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpDelete]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteProfilePictureCommand(), cancellationToken);
        return NoContent();
    }

    private static bool IsJpegContentType(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var parsed)
        && string.Equals(parsed.MediaType.Value, ProfilePictureRules.MediaType, StringComparison.OrdinalIgnoreCase);

    private async Task<byte[]?> ReadBodyAsync(CancellationToken cancellationToken)
    {
        using var body = new MemoryStream();
        var buffer = new byte[ProfilePictureResponse.ReadBufferBytes];
        int read;
        while ((read = await Request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (body.Length + read > ProfilePictureRules.MaxBytes)
            {
                return null;
            }

            body.Write(buffer, 0, read);
        }

        return body.ToArray();
    }
}
