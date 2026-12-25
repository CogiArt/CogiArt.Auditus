using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OwnerMove : Migration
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

            migrationBuilder.AddColumn<Guid>(
                name: "move_number",
                table: "owner_account",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "owner_move_used",
                columns: table => new
                {
                    number = table.Column<Guid>(type: "uuid", nullable: false),
                    used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_move_used", x => x.number);
                    table.CheckConstraint("ck_owner_move_used_reason", "reason IN (0, 1)");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event",
                sql: "method IS NULL OR method IN (0, 1, 2, 3, 4, 5)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session",
                sql: "auth_method IN (0, 1, 2, 3, 4, 5)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_account_move_number",
                table: "owner_account",
                sql: "own_door_mark IS NULL OR own_door_mark NOT IN ('move-running', 'at-house') OR move_number IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The checks of the earlier release refuse these rows.
            migrationBuilder.Sql("DELETE FROM owner_session WHERE auth_method = 5;");
            migrationBuilder.Sql("DELETE FROM sign_in_event WHERE method = 5 OR kind = 28;");

            migrationBuilder.DropTable(
                name: "owner_move_used");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_account_move_number",
                table: "owner_account");

            migrationBuilder.DropColumn(
                name: "move_number",
                table: "owner_account");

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
        }
    }
}
