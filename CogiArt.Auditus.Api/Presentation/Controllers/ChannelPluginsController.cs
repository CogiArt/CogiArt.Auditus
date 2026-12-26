// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.ChannelPlugins;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Controllers;

/// <summary>
/// Channel plugins (design section 5). Listing needs the session. The preview reads a raw ZIP body and stores nothing. Installing or
/// updating (exactly the previewed bytes, named by their SHA-256), switching on or off and removing need a fresh sign-in in an
/// unrestricted session and write a row of the sign-in log, which alerts the owner. A ZIP body over
/// <see cref="ChannelPluginLimits.MaxPackageBytes"/> is refused with 413, also when it comes without a length. A refused package is a
/// 400 with the word of its reason, a removal while accounts use the plugin a 409 with their count.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/channel-plugins")]
public sealed class ChannelPluginsController(IMediator mediator) : ControllerBase
{
    private const int ReadChunkBytes = 16 * 1024;

    /// <response code="200">The installed plugins, ordered by name.</response>
    [HttpGet]
    public Task<IReadOnlyList<ChannelPluginSummary>> Get([FromQuery] string? language, CancellationToken cancellationToken) =>
        mediator.Send(new GetChannelPluginsQuery(language), cancellationToken);

    /// <response code="200">The preview. Nothing was stored.</response>
    /// <response code="400">The package is refused. Body: <c>reason</c>.</response>
    /// <response code="413">The body is larger than a package may be.</response>
    [HttpPost("preview")]
    [KcWrite(KcWriteKind.OwnPage)]
    [RequestSizeLimit(ChannelPluginLimits.MaxPackageBytes)]
    public async Task<IActionResult> Preview([FromQuery] string? language, CancellationToken cancellationToken)
    {
        if (await ReadPackageAsync(cancellationToken) is not { } package)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var outcome = await mediator.Send(new PreviewChannelPluginCommand(package, language), cancellationToken);
        return outcome.Preview is { } preview ? Ok(preview) : BadRequest(new ChannelPluginRefusal(outcome.Reason!));
    }

    /// <response code="201">Installed, switched on. Body: <c>id</c>, <c>version</c>.</response>
    /// <response code="200">Updated; the switch is kept. Body: <c>id</c>, <c>version</c>.</response>
    /// <response code="400">Refused (hashMismatch, fieldInUse or a package reason). Body: <c>reason</c>.</response>
    /// <response code="409">The installed package is not the one the preview compared with (installed, changed or removed in between);
    /// preview again.</response>
    /// <response code="413">The body is larger than a package may be.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPost]
    [KcWrite(KcWriteKind.OwnPage)]
    [RequestSizeLimit(ChannelPluginLimits.MaxPackageBytes)]
    public async Task<IActionResult> Install(
        [FromQuery] string? sha256, [FromQuery] string? installedSha256, CancellationToken cancellationToken)
    {
        if (await ReadPackageAsync(cancellationToken) is not { } package)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var outcome = await mediator.Send(
            new InstallChannelPluginCommand(
                package, sha256 ?? string.Empty, string.IsNullOrEmpty(installedSha256) ? null : installedSha256, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
            cancellationToken);
        return outcome.Result switch
        {
            ChannelPluginInstallResult.Installed => StatusCode(StatusCodes.Status201Created, outcome.Installed),
            ChannelPluginInstallResult.Updated => Ok(outcome.Installed),
            ChannelPluginInstallResult.Refused => BadRequest(new ChannelPluginRefusal(outcome.Reason!)),
            _ => Conflict(),
        };
    }

    /// <response code="204">Switched.</response>
    /// <response code="404">No plugin has this id.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPut("{id}/enabled")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> SetEnabled(string id, [FromBody] ChannelPluginEnabledInput input, CancellationToken cancellationToken) =>
        await mediator.Send(
            new SetChannelPluginEnabledCommand(id, input.Enabled, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
            cancellationToken)
            ? NoContent()
            : NotFound();

    /// <response code="204">Removed.</response>
    /// <response code="404">No plugin has this id.</response>
    /// <response code="409">Accounts still use it. Body: <c>accounts</c>.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete("{id}")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        var removal = await mediator.Send(
            new DeleteChannelPluginCommand(id, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
            cancellationToken);
        return removal.Result switch
        {
            ChannelPluginRemoveResult.Removed => NoContent(),
            ChannelPluginRemoveResult.InUse => Conflict(new ChannelPluginInUse(removal.Accounts)),
            _ => NotFound(),
        };
    }

    private async Task<byte[]?> ReadPackageAsync(CancellationToken cancellationToken)
    {
        if (Request.ContentLength > ChannelPluginLimits.MaxPackageBytes)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await Request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > ChannelPluginLimits.MaxPackageBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
