using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedAiSelection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_notification_event_kind",
                table: "owner_notification_event");

            migrationBuilder.CreateTable(
                name: "shared_ai_selection",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    link_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    base_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    api_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    requires_api_key = table.Column<bool>(type: "boolean", nullable: false),
                    protected_api_key = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    api_model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    pause = table.Column<short>(type: "smallint", nullable: false),
                    changed_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    confirmed_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    stamp = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shared_ai_selection", x => x.id);
                    table.CheckConstraint("ck_shared_ai_selection_pause", "pause IN (0, 1, 2, 3, 4, 5, 6, 7)");
                    table.CheckConstraint("ck_shared_ai_selection_single_row", "id = 1");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_notification_event_kind",
                table: "owner_notification_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "shared_ai_selection");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_notification_event_kind",
                table: "owner_notification_event");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_notification_event_kind",
                table: "owner_notification_event",
                sql: "kind IN (0, 1, 2, 3, 4)");
        }
    }
}
