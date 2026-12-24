// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// The table <c>owner_session</c> and the rules the database keeps on it: the sign-in method and the device names are known values, the
/// idle and the absolute end lie after the sign-in, and the token hash is FieldLimits.SessionTokenHashLength lower-case hex characters. Also the statements that lock
/// the owner row for the rest of a transaction: <see cref="OwnerCredentialVersionLockSql"/> reads the credential version under that lock,
/// so a new session and a change that ends sign-ins run one after the other.
/// </summary>
public static class OwnerSessionCheckConstraints
{
    public const string Table = "owner_session";
    public const string TokenHashIndexName = "ix_owner_session_token_hash";
    public const string OwnerIndexName = "ix_owner_session_owner_id";

    public const string AuthMethodName = "ck_owner_session_auth_method";
    public const string DevicePlatformName = "ck_owner_session_device_platform";
    public const string DeviceBrowserName = "ck_owner_session_device_browser";
    public const string ExpiryName = "ck_owner_session_expiry";
    public const string TokenHashName = "ck_owner_session_token_hash";

    public const string OwnerRowLockSql = "SELECT password_hash AS \"Value\" FROM owner_account WHERE id = {0} FOR UPDATE";

    /// <summary>The database draws the start of the credential version per row, from 2 to 2^48 + 1 (never 0 or 1), so a number read from one owner row never
    /// fits another one; far more than 2^62 raises are left before the column overflows.</summary>
    public const string OwnerCredentialVersionDefaultSql = "(floor(random() * 281474976710656))::bigint + 2";

    public const string OwnerCredentialVersionLockSql = "SELECT credential_version AS \"Value\" FROM owner_account WHERE id = {0} FOR UPDATE";

    public static string AuthMethod { get; } = EnumCheckSql.InRange<OwnerAuthMethod>("auth_method");

    public static string DevicePlatform { get; } = EnumCheckSql.InRange<DevicePlatform>("device_platform");

    public static string DeviceBrowser { get; } = EnumCheckSql.InRange<DeviceBrowser>("device_browser");

    public static string Expiry { get; } = "idle_expires_utc > created_utc AND absolute_expires_utc > created_utc";

    public static string TokenHash { get; } = "token_hash ~ '^[0-9a-f]{" + FieldLimits.SessionTokenHashLength + "}$'";
}
