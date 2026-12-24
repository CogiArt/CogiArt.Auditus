// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Ends the pending links of an account that is being removed, before the removal takes the account's lock.
/// </summary>
public interface ILinkedDeviceLinkRemoval
{
    /// <summary>
    /// Ends every pending link of the account as Cancelled: a helper that has not reported a linked device gets <c>cancelLink</c> and
    /// is watched for a device that is reported all the same, one that has gets <c>unlink</c> (the new device is the owner's, and he is
    /// deleting the account); the helper is ended and its store folder deleted. A link whose result is being stored is waited for (it
    /// is adopted or refused by the supervisor).
    /// </summary>
    /// <returns>Whether a new device was unlinked here and the network confirmed every such unlink</returns>
    Task<bool> EndLinksOfAccountAsync(Guid accountId);
}
