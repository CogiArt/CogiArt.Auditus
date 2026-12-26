using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PasskeyNoticeKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_security_notice_kind",
                table: "owner_security_notice");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_security_notice_kind",
                table: "owner_security_notice",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The check of the earlier release refuses these rows.
            migrationBuilder.Sql("DELETE FROM owner_security_notice WHERE kind IN (8, 9);");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_security_notice_kind",
                table: "owner_security_notice");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_security_notice_kind",
                table: "owner_security_notice",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7)");
        }
    }
}
