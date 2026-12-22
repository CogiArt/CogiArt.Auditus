using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AppLinkClients : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.CreateTable(
                name: "app_link_client",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    code_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    protected_code_secret = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    code_expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    protected_link_key = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    allowed_sections = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_link_client", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26)");

            migrationBuilder.CreateIndex(
                name: "ix_app_link_client_code_hash",
                table: "app_link_client",
                column: "code_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_app_link_client_token_hash",
                table: "app_link_client",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "app_link_client");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25)");
        }
    }
}
