using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VaultDeviceLabelPlatform : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "arch",
                table: "vault_device",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "label",
                table: "vault_device",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "os",
                table: "vault_device",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_device_label",
                table: "vault_device",
                sql: "label IS NULL OR char_length(label) BETWEEN 1 AND 40");

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_device_platform",
                table: "vault_device",
                sql: "(os IS NULL OR os IN ('win', 'mac', 'linux', 'cros', 'android', 'openbsd', 'fuchsia')) AND (arch IS NULL OR arch IN ('x86-64', 'x86-32', 'arm64', 'arm', 'mips64', 'mips', 'riscv64'))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_device_label",
                table: "vault_device");

            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_device_platform",
                table: "vault_device");

            migrationBuilder.DropColumn(
                name: "arch",
                table: "vault_device");

            migrationBuilder.DropColumn(
                name: "label",
                table: "vault_device");

            migrationBuilder.DropColumn(
                name: "os",
                table: "vault_device");
        }
    }
}
