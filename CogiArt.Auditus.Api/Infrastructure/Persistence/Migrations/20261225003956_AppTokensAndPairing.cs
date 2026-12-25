using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AppTokensAndPairing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "issued_for",
                table: "mcp_access_token",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "renewal_expires_utc",
                table: "mcp_access_token",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "renewal_hash",
                table: "mcp_access_token",
                type: "character(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "renewal_set_utc",
                table: "mcp_access_token",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "renewal_suffix",
                table: "mcp_access_token",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "renewed_utc",
                table: "mcp_access_token",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "paired_by_root",
                table: "app_link_client",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "pairing_app_name",
                table: "app_link_client",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "return_origin",
                table: "app_link_client",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "mcp_app_token_event",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    app = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    token_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_app_token_event", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_mcp_access_token_issued_for",
                table: "mcp_access_token",
                column: "issued_for",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_mcp_access_token_renewal_hash",
                table: "mcp_access_token",
                column: "renewal_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_mcp_app_token_event_occurred_utc",
                table: "mcp_app_token_event",
                column: "occurred_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mcp_app_token_event");

            migrationBuilder.DropIndex(
                name: "ux_mcp_access_token_issued_for",
                table: "mcp_access_token");

            migrationBuilder.DropIndex(
                name: "ux_mcp_access_token_renewal_hash",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "issued_for",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewal_expires_utc",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewal_hash",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewal_set_utc",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewal_suffix",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewed_utc",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "paired_by_root",
                table: "app_link_client");

            migrationBuilder.DropColumn(
                name: "pairing_app_name",
                table: "app_link_client");

            migrationBuilder.DropColumn(
                name: "return_origin",
                table: "app_link_client");
        }
    }
}
