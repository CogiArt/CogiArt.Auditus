using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OwnerOwnDoorMark : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "own_door_mark",
                table: "owner_account",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "own_door_mark",
                table: "owner_account");
        }
    }
}
