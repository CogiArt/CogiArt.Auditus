// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Auditus.Api.Domain.Enums;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// The table <c>channel_plugin</c> and its checks (design section 4): <see cref="Values"/> requires a valid plugin id, an <c>X.Y.Z</c>
/// version, a non-empty name, a lower-case hex SHA-256 and a non-empty package. <see cref="CursorStateOnlyPluginRow"/> on
/// <c>chat_cursor</c> keeps a plugin state only on a <see cref="ChatCursorKind.PluginState"/> row; <see cref="AccountForeignKeyName"/> is
/// the restricting foreign key from <c>source_account.plugin_id</c>.
/// </summary>
public static class ChannelPluginTables
{
    public const string Table = "channel_plugin";
    public const string ValuesName = "ck_channel_plugin_values";
    public const string CursorStateOnlyPluginRowName = "ck_chat_cursor_plugin_state";
    public const string AccountForeignKeyName = "fk_source_account_channel_plugin_plugin_id";

    public static string Values { get; } =
        $"id ~ '{ChannelPluginColumnLimits.IdPattern}' AND version ~ '{ChannelPluginColumnLimits.VersionPattern}' AND length(btrim(name)) > 0 " +
        $"AND sha256 ~ '{ChannelPluginColumnLimits.Sha256HexPattern}' AND length(package) > 0";

    public static string CursorStateOnlyPluginRow { get; } =
        $"plugin_state IS NULL OR cursor_kind = {(int)ChatCursorKind.PluginState}";
}
