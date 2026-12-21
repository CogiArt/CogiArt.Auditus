using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SpeechRecognitionModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "recognition_model",
                table: "speech_setting",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_speech_setting_recognition_model",
                table: "speech_setting",
                sql: "recognition_model IN ('parakeet-tdt-0.6b-v3-int8', 'ribbon-1-int8')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_speech_setting_recognition_model",
                table: "speech_setting");

            migrationBuilder.DropColumn(
                name: "recognition_model",
                table: "speech_setting");
        }
    }
}
