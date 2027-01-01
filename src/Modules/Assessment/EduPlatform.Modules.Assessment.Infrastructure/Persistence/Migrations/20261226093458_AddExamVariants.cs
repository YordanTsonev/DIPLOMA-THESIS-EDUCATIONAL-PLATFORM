using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduPlatform.Modules.Assessment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExamVariants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "shuffle_options",
                schema: "assessment",
                table: "exams",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "shuffle_questions",
                schema: "assessment",
                table: "exams",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "shuffle_options",
                schema: "assessment",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "shuffle_questions",
                schema: "assessment",
                table: "exams");
        }
    }
}
