using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VaultDeviceExtensionVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "extension_version",
                table: "vault_device",
                type: "character varying(17)",
                maxLength: 17,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_device_extension_version",
                table: "vault_device",
                sql: "extension_version IS NULL OR extension_version ~ '^(0|[1-9][0-9]{0,4})\\.(0|[1-9][0-9]{0,4})\\.(0|[1-9][0-9]{0,4})$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_device_extension_version",
                table: "vault_device");

            migrationBuilder.DropColumn(
                name: "extension_version",
                table: "vault_device");
        }
    }
}
