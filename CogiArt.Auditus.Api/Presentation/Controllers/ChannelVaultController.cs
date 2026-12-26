// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Options;
using CogiArt.Auditus.Api.Application.Queries;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using CogiArt.Auditus.Api.Presentation.Constants;
using CogiArt.Auditus.Api.Presentation.Security;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Controllers;

/// <summary>
/// The owner's routes of the channel vault: the overview, the download of the packed browser extension of this installation for
/// Chromium or Firefox (404 for any other target word and when it has none), the one-time pairing code for a browser extension, the owner's label and the revocation of a paired device, the
/// removal of a revoked device from the list and the deletion of the vault.
/// The owner's session is required; a device token is never accepted here. The pairing code and
/// the deletion need a fresh sign-in on an unrestricted session, the label, the revocation and the removal an unrestricted session. The code is in the answer of
/// the create request only. The server holds ciphertext only, so no route reads or writes a login.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/vault")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class ChannelVaultController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<VaultOverview> GetOverview(CancellationToken cancellationToken) =>
        mediator.Send(new GetVaultOverviewQuery(), cancellationToken);

    /// <response code="200">The zip of the extension for that browser family, as an attachment.</response>
    /// <response code="404">The target is not <c>chromium</c> or <c>firefox</c>, or this installation has no packed extension (a
    /// development checkout).</response>
    [HttpGet("extension/{target}")]
    public async Task<IActionResult> DownloadExtension(string target, CancellationToken cancellationToken)
    {
        if (!VaultExtensionDownload.Targets.TryGetValue(target, out var known))
        {
            return NotFound();
        }

        var path = await mediator.Send(new GetVaultExtensionPackageQuery(known), cancellationToken);
        return path is null ? NotFound() : PhysicalFile(path, VaultExtensionDownload.MediaType, VaultExtensionOptions.FileNameOf(known));
    }

    /// <response code="201">Created. Body: the code (for example <c>ABCD-EFGH</c>) and the time it stops working.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPost("pairing-code")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> CreatePairingCode(CancellationToken cancellationToken)
    {
        var created = await mediator.Send(
            new CreateVaultPairingCodeCommand(OwnerSessionFeature.Of(HttpContext)!.Id), cancellationToken);
        return created is null ? Unauthorized() : StatusCode(StatusCodes.Status201Created, created);
    }

    /// <response code="204">The label is stored (also for a revoked device).</response>
    /// <response code="400">The label is empty, longer than forty characters or holds a control or format character.</response>
    /// <response code="404">No device has this id.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("devices/{id:guid}")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> RenameDevice(Guid id, [FromBody] VaultDeviceLabelInput input, CancellationToken cancellationToken) =>
        await mediator.Send(new RenameVaultDeviceCommand(id, input.Label), cancellationToken) switch
        {
            RenameVaultDeviceResult.Renamed => NoContent(),
            RenameVaultDeviceResult.LabelInvalid => BadRequest(),
            _ => NotFound(),
        };

    /// <response code="204">Revoked (also when it was revoked before).</response>
    /// <response code="404">No device has this id.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpDelete("devices/{id:guid}")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> RevokeDevice(Guid id, CancellationToken cancellationToken) =>
        await mediator.Send(new RevokeVaultDeviceCommand(id), cancellationToken) ? NoContent() : NotFound();

    /// <response code="204">The revoked device is deleted and leaves the list.</response>
    /// <response code="404">No device has this id.</response>
    /// <response code="409">The device is still active; it must be revoked first.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpDelete("devices/{id:guid}/record")]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> RemoveDevice(Guid id, CancellationToken cancellationToken) =>
        await mediator.Send(new RemoveVaultDeviceCommand(id), cancellationToken) switch
        {
            RemoveVaultDeviceResult.Removed => NoContent(),
            RemoveVaultDeviceResult.StillActive => Conflict(),
            _ => NotFound(),
        };

    /// <response code="204">Every entry and the vault row are deleted; paired devices stay and see a new, empty vault.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete]
    [KcWrite(KcWriteKind.OwnPage)]
    public async Task<IActionResult> DeleteVault(CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteVaultCommand(), cancellationToken);
        return NoContent();
    }
}
