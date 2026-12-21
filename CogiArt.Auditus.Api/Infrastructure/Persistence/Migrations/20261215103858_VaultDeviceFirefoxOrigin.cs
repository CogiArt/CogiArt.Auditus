using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VaultDeviceFirefoxOrigin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_device_origin",
                table: "vault_device");

            migrationBuilder.AlterColumn<string>(
                name: "origin",
                table: "vault_device",
                type: "character varying(52)",
                maxLength: 52,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(51)",
                oldMaxLength: 51);

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_device_origin",
                table: "vault_device",
                sql: "origin ~ '^chrome-extension://[a-p]{32}$' OR origin ~ '^moz-extension://[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM vault_device WHERE origin LIKE 'moz-extension://%';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_device_origin",
                table: "vault_device");

            migrationBuilder.AlterColumn<string>(
                name: "origin",
                table: "vault_device",
                type: "character varying(51)",
                maxLength: 51,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(52)",
                oldMaxLength: 52);

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_device_origin",
                table: "vault_device",
                sql: "origin ~ '^chrome-extension://[a-p]{32}$'");
        }
    }
}
