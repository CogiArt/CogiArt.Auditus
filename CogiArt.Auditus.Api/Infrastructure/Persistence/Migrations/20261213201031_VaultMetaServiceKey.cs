using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VaultMetaServiceKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_entry_service_key",
                table: "vault_entry");

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_entry_service_key",
                table: "vault_entry",
                sql: "service_key IN ('github', 'facebook', 'instagram', 'linkedin', 'reddit', 'discord', 'tiktok', 'snapchat', 'quora', 'pinterest', 'tumblr', 'teams', 'meta', 'slack', 'mastodon', 'misskey', 'hackernews', 'discourse')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM vault_entry WHERE service_key = 'meta';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_entry_service_key",
                table: "vault_entry");

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_entry_service_key",
                table: "vault_entry",
                sql: "service_key IN ('github', 'facebook', 'instagram', 'linkedin', 'reddit', 'discord', 'tiktok', 'snapchat', 'quora', 'pinterest', 'tumblr', 'teams', 'slack', 'mastodon', 'misskey', 'hackernews', 'discourse')");
        }
    }
}
