using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedSignIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session");

            migrationBuilder.CreateTable(
                name: "app_link_source",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    link_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_address = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    source_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    protected_token = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    protected_link_key = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    same_server_link_id = table.Column<Guid>(type: "uuid", nullable: true),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    last_check_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_success_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    problem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    content_tag = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_link_source", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "app_sign_in_link_mark",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    revoked_link_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_sign_in_link_mark", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "app_sign_in_own_sign_out",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    link_id = table.Column<Guid>(type: "uuid", nullable: false),
                    applied_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    own_ended_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    kept_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    credential_version = table.Column<long>(type: "bigint", nullable: true),
                    change_notice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    change_notice_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    change_house_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    change_tried_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ended_notice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ended_notice_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ended_house_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    silent_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    silent_kind = table.Column<int>(type: "integer", nullable: true),
                    silent_house_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    silent_notice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    back_notice_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_sign_in_own_sign_out", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "app_sign_in_session",
                columns: table => new
                {
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    link_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    verifier_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    protected_reference = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    confirmed_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    source_ends_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    asked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_sign_in_session", x => x.session_id);
                });

            migrationBuilder.CreateTable(
                name: "app_sign_in_sign_off",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    link_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    protected_reference = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_sign_in_sign_off", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "emergency_link",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    value_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    invalidated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reported_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_emergency_link", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "owner_security_notice",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_security_notice", x => x.id);
                    table.CheckConstraint("ck_owner_security_notice_kind", "kind IN (0, 1, 2, 3, 4, 5, 6, 7)");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event",
                sql: "method IS NULL OR method IN (0, 1, 2, 3, 4)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session",
                sql: "auth_method IN (0, 1, 2, 3, 4)");

            migrationBuilder.CreateIndex(
                name: "ix_emergency_link_value_hash",
                table: "emergency_link",
                column: "value_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The checks of the earlier release refuse these rows.
            migrationBuilder.Sql("DELETE FROM owner_session WHERE auth_method = 4;");
            migrationBuilder.Sql("DELETE FROM sign_in_event WHERE method = 4 OR kind = 27;");

            migrationBuilder.DropTable(
                name: "app_link_source");

            migrationBuilder.DropTable(
                name: "app_sign_in_link_mark");

            migrationBuilder.DropTable(
                name: "app_sign_in_own_sign_out");

            migrationBuilder.DropTable(
                name: "app_sign_in_session");

            migrationBuilder.DropTable(
                name: "app_sign_in_sign_off");

            migrationBuilder.DropTable(
                name: "emergency_link");

            migrationBuilder.DropTable(
                name: "owner_security_notice");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event",
                sql: "method IS NULL OR method IN (0, 1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session",
                sql: "auth_method IN (0, 1, 2, 3)");
        }
    }
}
