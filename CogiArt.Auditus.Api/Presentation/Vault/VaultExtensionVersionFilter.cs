// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Application.Commands;
using CogiArt.Auditus.Api.Application.Resources;
using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CogiArt.Auditus.Api.Presentation.Vault;

/// <summary>
/// Refuses a device request of an extension that is too old for this server with 426 and the body <c>{ result: "ExtensionTooOld" }</c>,
/// the same refusal shape as every other device route. The version comes from the header <see cref="VaultExtensionHeaders.Version"/>
/// (exactly one value; none, several or a malformed one count as too old). The filter runs as a resource filter: after the token check,
/// so a request without a valid device token still gets its 401 (the extension drops its pairing on a 401, never on a 426), and before
/// the body is read. An anonymous action (the pairing) is left alone. The device id comes from the signed-in principal (a principal
/// without one is refused like a too old extension, so the check never fails open); a well-formed version is stored as the device's last
/// seen version, also when it is too old.
/// </summary>
/// <param name="mediator">Dispatches the version check</param>
public sealed class VaultExtensionVersionFilter(IMediator mediator) : IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (IsAnonymous(context))
        {
            await next();
            return;
        }

        if (!TryReadDeviceId(context.HttpContext, out var deviceId))
        {
            context.Result = TooOld(VaultExtensionVersionCheck.ExtensionTooOld);
            return;
        }

        var headers = context.HttpContext.Request.Headers;
        var version = headers.TryGetValue(VaultExtensionHeaders.Version, out var values) && values.Count == 1 ? values[0] : null;
        var check = await mediator.Send(new CheckVaultExtensionVersionCommand(deviceId, version), context.HttpContext.RequestAborted);
        if (check == VaultExtensionVersionCheck.Supported)
        {
            await next();
            return;
        }

        context.Result = TooOld(check);
    }

    private static ObjectResult TooOld(VaultExtensionVersionCheck check) =>
        new(new VaultRefusal(check.ToString())) { StatusCode = StatusCodes.Status426UpgradeRequired };

    private static bool IsAnonymous(ResourceExecutingContext context) =>
        context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any();

    private static bool TryReadDeviceId(HttpContext httpContext, out Guid deviceId)
    {
        deviceId = Guid.Empty;
        var claim = httpContext.User.FindFirst(VaultClaimTypes.DeviceId);
        return claim is not null && Guid.TryParse(claim.Value, out deviceId);
    }
}
