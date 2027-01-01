using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduPlatform.Modules.SchoolStructure.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAcademicTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "first_term_ends_on",
                schema: "school",
                table: "academic_years",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "second_term_starts_on",
                schema: "school",
                table: "academic_years",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "first_term_ends_on",
                schema: "school",
                table: "academic_years");

            migrationBuilder.DropColumn(
                name: "second_term_starts_on",
                schema: "school",
                table: "academic_years");
        }
    }
}
