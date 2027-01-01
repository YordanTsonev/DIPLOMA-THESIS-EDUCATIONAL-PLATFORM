using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduPlatform.Modules.Gradebook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExcuseReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "excused_at",
                schema: "gradebook",
                table: "absences",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "excused_for",
                schema: "gradebook",
                table: "absences",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "excused_at",
                schema: "gradebook",
                table: "absences");

            migrationBuilder.DropColumn(
                name: "excused_for",
                schema: "gradebook",
                table: "absences");
        }
    }
}
