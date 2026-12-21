using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Auditus.Api.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Moves the Qwen Cloud preset to its Token Plan address (owner decision 2026-12-18), but only where the stored address is still
    /// the former preset address (pay-as-you-go, Singapore): an address the user changed stays, and no key is touched. Down changes
    /// nothing, because an address that was already the Token Plan address before Up cannot be told apart.
    /// </summary>
    public partial class QwenTokenPlanPreset : Migration
    {
        private const string Table = "llm_provider_setting";
        private const string ProviderIdColumn = "provider_id";
        private const string BaseUrlColumn = "base_url";
        private const string QwenProviderId = "qwen";
        private const string FormerQwenBaseUrl = "https://ap-southeast-1.maas.qwencloudapi.com/compatible-mode/v1/";
        private const string TokenPlanQwenBaseUrl = "https://token-plan.maas.qwencloudapi.com/compatible-mode/v1/";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                $"UPDATE {Table} SET {BaseUrlColumn} = '{TokenPlanQwenBaseUrl}' " +
                $"WHERE {ProviderIdColumn} = '{QwenProviderId}' AND {BaseUrlColumn} = '{FormerQwenBaseUrl}'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
