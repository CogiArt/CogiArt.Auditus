// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// The ways in a restored database holds that <see cref="AfterRestoreCleanup"/> leaves alone and the owner checks. Null means the
/// database does not have that table or column yet.
/// </summary>
/// <param name="Owners">Owner rows, 0 or 1; with it the password</param>
/// <param name="Authenticators">Set up authenticator apps, 0 or 1</param>
/// <param name="Passkeys">Passkeys that stay</param>
/// <param name="UnusedRecoveryCodes">Recovery codes that sign in; some may have been used after the backup was made</param>
public sealed record AfterRestoreKept(int? Owners, int? Authenticators, int? Passkeys, int? UnusedRecoveryCodes);
