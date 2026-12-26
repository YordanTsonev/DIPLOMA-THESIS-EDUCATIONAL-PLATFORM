using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduPlatform.Modules.Gradebook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGradeTerm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "term_number",
                schema: "gradebook",
                table: "grades",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "term_number",
                schema: "gradebook",
                table: "grades");
        }
    }
}
