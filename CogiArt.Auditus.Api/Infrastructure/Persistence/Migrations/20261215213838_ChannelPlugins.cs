using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChannelPlugins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_setup_fallback_use_kind",
                table: "setup_fallback_use");

            migrationBuilder.DropCheckConstraint(
                name: "ck_channel_setup_choice_kind",
                table: "channel_setup_choice");

            migrationBuilder.AddColumn<string>(
                name: "plugin_id",
                table: "source_account",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "plugin_settings",
                table: "source_account",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "plugin_user_id",
                table: "source_account",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "plugin_state",
                table: "chat_cursor",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "channel_plugin",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    package = table.Column<byte[]>(type: "bytea", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_signed = table.Column<bool>(type: "boolean", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    open_link_host = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    open_link = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    host_field_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    installed_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_channel_plugin", x => x.id);
                    table.CheckConstraint("ck_channel_plugin_values", "id ~ '^[a-z][a-z0-9-]{2,39}$' AND version ~ '^[0-9]{1,9}[.][0-9]{1,9}[.][0-9]{1,9}$' AND length(btrim(name)) > 0 AND sha256 ~ '^[0-9a-f]{64}$' AND length(package) > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_source_account_plugin_user",
                table: "source_account",
                columns: new[] { "plugin_id", "external_user_id" },
                unique: true,
                filter: "\"kind\" = 9");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2) OR (kind = 2 AND auth_kind = 3) OR (kind = 3 AND auth_kind = 4) OR (kind = 4 AND auth_kind = 4) OR (kind = 5 AND auth_kind = 5) OR (kind = 7 AND auth_kind = 8) OR (kind = 8 AND auth_kind = 7) OR (kind = 6 AND auth_kind = 6) OR (kind = 9 AND auth_kind = 9)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_plugin_columns",
                table: "source_account",
                sql: "(kind = 9 AND coalesce(plugin_id, '') ~ '^[a-z][a-z0-9-]{2,39}$' AND plugin_settings IS NOT NULL AND length(plugin_settings) <= 2000 AND length(coalesce(plugin_user_id, '')) BETWEEN 1 AND 200 AND coalesce(external_user_id, '') ~ '^[A-Z2-7]{26}$' AND length(protected_secret) > 0) OR (kind <> 9 AND plugin_id IS NULL AND plugin_settings IS NULL AND plugin_user_id IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_setup_fallback_use_kind",
                table: "setup_fallback_use",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_chat_cursor_plugin_state",
                table: "chat_cursor",
                sql: "plugin_state IS NULL OR cursor_kind = 6");

            migrationBuilder.AddCheckConstraint(
                name: "ck_channel_setup_choice_kind",
                table: "channel_setup_choice",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9)");

            migrationBuilder.AddForeignKey(
                name: "fk_source_account_channel_plugin_plugin_id",
                table: "source_account",
                column: "plugin_id",
                principalTable: "channel_plugin",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM message_note WHERE message_ref_id IN (SELECT r.id FROM message_ref r JOIN source_account a ON a.id = r.source_account_id WHERE a.kind = 9);");
            migrationBuilder.Sql("DELETE FROM message_ref WHERE source_account_id IN (SELECT id FROM source_account WHERE kind = 9);");
            migrationBuilder.Sql("DELETE FROM chat_cursor WHERE source_account_id IN (SELECT id FROM source_account WHERE kind = 9);");
            migrationBuilder.Sql("DELETE FROM source_account WHERE kind = 9;");
            migrationBuilder.Sql("DELETE FROM channel_setup_choice WHERE kind = 9;");
            migrationBuilder.Sql("DELETE FROM setup_fallback_use WHERE kind = 9;");
            migrationBuilder.Sql("DELETE FROM sign_in_event WHERE kind = 25;");

            migrationBuilder.DropForeignKey(
                name: "fk_source_account_channel_plugin_plugin_id",
                table: "source_account");

            migrationBuilder.DropTable(
                name: "channel_plugin");

            migrationBuilder.DropIndex(
                name: "ix_source_account_plugin_user",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_plugin_columns",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_setup_fallback_use_kind",
                table: "setup_fallback_use");

            migrationBuilder.DropCheckConstraint(
                name: "ck_chat_cursor_plugin_state",
                table: "chat_cursor");

            migrationBuilder.DropCheckConstraint(
                name: "ck_channel_setup_choice_kind",
                table: "channel_setup_choice");

            migrationBuilder.DropColumn(
                name: "plugin_id",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "plugin_settings",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "plugin_user_id",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "plugin_state",
                table: "chat_cursor");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2) OR (kind = 2 AND auth_kind = 3) OR (kind = 3 AND auth_kind = 4) OR (kind = 4 AND auth_kind = 4) OR (kind = 5 AND auth_kind = 5) OR (kind = 7 AND auth_kind = 8) OR (kind = 8 AND auth_kind = 7) OR (kind = 6 AND auth_kind = 6)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_setup_fallback_use_kind",
                table: "setup_fallback_use",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_channel_setup_choice_kind",
                table: "channel_setup_choice",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8)");
        }
    }
}
