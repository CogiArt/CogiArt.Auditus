using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LibraryMcpTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "scope",
                table: "mcp_access_token",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE mcp_access_token SET scope = CASE masking WHEN 1 THEN 'unmasked' ELSE 'masked' END;");

            migrationBuilder.Sql(
                "UPDATE mcp_access_token SET revoked_utc = now() " +
                "WHERE (kind <> 0 OR access_mode <> 0) AND revoked_utc IS NULL;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_mcp_access_token_access_mode",
                table: "mcp_access_token");

            migrationBuilder.DropCheckConstraint(
                name: "ck_mcp_access_token_kind",
                table: "mcp_access_token");

            migrationBuilder.DropCheckConstraint(
                name: "ck_mcp_access_token_masking",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "access_mode",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "masking",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "oauth_grant_id",
                table: "mcp_access_token");

            migrationBuilder.RenameIndex(
                name: "ix_mcp_access_token_token_hash",
                table: "mcp_access_token",
                newName: "ux_mcp_access_token_token_hash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "ux_mcp_access_token_token_hash",
                table: "mcp_access_token",
                newName: "ix_mcp_access_token_token_hash");

            migrationBuilder.AddColumn<short>(
                name: "access_mode",
                table: "mcp_access_token",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<short>(
                name: "kind",
                table: "mcp_access_token",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<short>(
                name: "masking",
                table: "mcp_access_token",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<Guid>(
                name: "oauth_grant_id",
                table: "mcp_access_token",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE mcp_access_token SET masking = CASE WHEN scope = 'unmasked' THEN 1 ELSE 0 END;");

            migrationBuilder.DropColumn(
                name: "scope",
                table: "mcp_access_token");

            migrationBuilder.AddCheckConstraint(
                name: "ck_mcp_access_token_access_mode",
                table: "mcp_access_token",
                sql: "access_mode IN (0, 1)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_mcp_access_token_kind",
                table: "mcp_access_token",
                sql: "kind IN (0, 1)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_mcp_access_token_masking",
                table: "mcp_access_token",
                sql: "masking IN (0, 1)");
        }
    }
}
