// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Enums;
using CogiArt.Auditus.Api.Domain.Models;

namespace CogiArt.Auditus.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the paired browser extensions. A device is found by the hash of its token; it is first revoked and only a
/// revoked device can be deleted; a device is active while it is not revoked (it has no expiry).
/// </summary>
public interface IVaultDeviceRepository
{
    /// <summary>
    /// Adds the device when fewer than <paramref name="maxActive"/> devices are active; the count and the insert are one atomic step, so
    /// additions at the same moment cannot pass the limit together. False when the limit is reached.
    /// </summary>
    /// <param name="device">The new device</param>
    /// <param name="maxActive">How many devices may be active</param>
    Task<bool> AddWithinLimitAsync(VaultDevice device, int maxActive, CancellationToken cancellationToken);

    /// <summary>Under the lock of the owner row: deletes the device just added when the owner is gone or the credential version moved
    /// since the exchange read it, so a pairing that ran beside a reset leaves nothing behind.</summary>
    /// <param name="id">The device just added</param>
    /// <param name="readCredentialVersion">The credential version read before the pairing code was used, null without an owner</param>
    /// <param name="cancellationToken">Cancels the statements</param>
    /// <returns>True when the device stays</returns>
    Task<bool> KeepIfOwnerUnchangedAsync(Guid id, long? readCredentialVersion, CancellationToken cancellationToken);

    /// <summary>How many devices are active (not revoked).</summary>
    Task<int> CountActiveAsync(CancellationToken cancellationToken);

    /// <summary>The device with this hash that is not revoked, or null.</summary>
    /// <param name="tokenHash">Lower-case hex SHA-256 of the token string</param>
    Task<VaultDevice?> FindActiveByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="usedUtc"/> as the last use of the device, but only when it was never used or last used before
    /// <paramref name="touchedBeforeUtc"/>, so a burst of calls writes the row at most once per interval.
    /// </summary>
    /// <param name="id">The device id</param>
    /// <param name="usedUtc">The time of this use</param>
    /// <param name="touchedBeforeUtc">A stored last use at or after this time is left as it is</param>
    Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="version"/> as the last seen extension version of the device, in one conditional statement that changes
    /// nothing when the stored version is already the same.
    /// </summary>
    /// <param name="id">The device id</param>
    /// <param name="version">A well-formed extension version</param>
    Task RecordExtensionVersionAsync(Guid id, string version, CancellationToken cancellationToken);

    /// <summary>Every device, newest first, revoked ones included.</summary>
    Task<IReadOnlyList<VaultDevice>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Writes the owner's label of the device, revoked or not; true when the device exists.</summary>
    /// <param name="id">The device id</param>
    /// <param name="label">The checked label</param>
    Task<bool> RenameAsync(Guid id, string label, CancellationToken cancellationToken);

    /// <summary>
    /// Revokes the device; true when it exists (also when it was revoked before, the first revocation time stays), false when it does
    /// not.
    /// </summary>
    /// <param name="id">The device id</param>
    /// <param name="revokedUtc">The time of the revocation</param>
    Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the device when it is revoked, in one conditional statement; <see cref="RemoveVaultDeviceResult.StillActive"/> when it is
    /// active (nothing changes), <see cref="RemoveVaultDeviceResult.NotFound"/> when no device has this id.
    /// </summary>
    /// <param name="id">The device id</param>
    Task<RemoveVaultDeviceResult> RemoveRevokedAsync(Guid id, CancellationToken cancellationToken);
}
