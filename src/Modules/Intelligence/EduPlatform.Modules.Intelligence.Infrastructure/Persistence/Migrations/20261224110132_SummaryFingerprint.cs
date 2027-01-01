using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduPlatform.Modules.Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SummaryFingerprint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "chunk_count",
                schema: "intelligence",
                table: "material_summaries");

            migrationBuilder.AddColumn<string>(
                name: "fingerprint",
                schema: "intelligence",
                table: "material_summaries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "fingerprint",
                schema: "intelligence",
                table: "material_summaries");

            migrationBuilder.AddColumn<int>(
                name: "chunk_count",
                schema: "intelligence",
                table: "material_summaries",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }
    }
}
