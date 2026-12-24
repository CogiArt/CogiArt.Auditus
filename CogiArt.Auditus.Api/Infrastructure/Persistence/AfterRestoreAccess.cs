// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// The access a restored database holds, as <see cref="AfterRestoreCleanup"/> counts it. Null means the database does not have that
/// table or column yet, because the backup is older than this program.
/// </summary>
/// <param name="Sessions">Sign-ins not revoked</param>
/// <param name="McpTokens">Tokens of AI tools not revoked</param>
/// <param name="AppConnections">Connected apps</param>
/// <param name="WaitingLinkCodes">Link codes waiting for an app</param>
/// <param name="ExtensionDevices">Browser extension devices not revoked</param>
/// <param name="ExtensionPairingCodes">Waiting pairing codes of the browser extension</param>
/// <param name="AnnouncedChanges">Rows of announced changes and of passkey waits</param>
/// <param name="WaitingPasskeys">Passkeys still in their wait when the backup was made</param>
public sealed record AfterRestoreAccess(
    int? Sessions,
    int? McpTokens,
    int? AppConnections,
    int? WaitingLinkCodes,
    int? ExtensionDevices,
    int? ExtensionPairingCodes,
    int? AnnouncedChanges,
    int? WaitingPasskeys);
