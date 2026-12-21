// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Constants;

/// <summary>
/// The stored sizes of channel plugins (design section 4): the plugin id (<see cref="IdPattern"/>, at most <see cref="IdLength"/>
/// characters), the version <c>X.Y.Z</c>, the manifest name, the hex SHA-256 of the package, the JSON of an account's non-secret
/// fields, the plain user id the plugin's check answered, the open-link template with the key of its host field, and the state a
/// plugin keeps per account.
/// </summary>
public static class ChannelPluginColumnLimits
{
    public const int IdLength = 40;
    public const int VersionLength = 32;
    public const int NameLength = 60;
    public const int Sha256HexLength = 64;
    public const int SettingsLength = 2000;
    public const int StateLength = 2000;
    public const int UserIdLength = 200;
    public const int OpenLinkLength = 300;
    public const int FieldKeyLength = 32;
    public const string IdPattern = "^[a-z][a-z0-9-]{2,39}$";
    public const string VersionPattern = "^[0-9]{1,9}[.][0-9]{1,9}[.][0-9]{1,9}$";
    public const string Sha256HexPattern = "^[0-9a-f]{64}$";
}
