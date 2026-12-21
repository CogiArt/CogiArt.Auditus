// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Receives what a linking helper reports: a step to show (QR or code, with its expiry), the linked own account, or the end of the
/// link without an account.
/// </summary>
public interface ILinkSessionListener
{
    Task OnStepAsync(bool isCode, string linkData, DateTime expiresUtc);

    Task OnLinkedAsync(LinkedDeviceSelf self);

    Task OnFailedAsync(LinkFailureReason reason);
}
