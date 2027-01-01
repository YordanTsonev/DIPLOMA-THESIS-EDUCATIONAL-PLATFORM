using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduPlatform.Modules.Communication.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReplyThreads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_announcement_replies_author_user_id",
                schema: "communication",
                table: "announcement_replies");

            migrationBuilder.AddColumn<Guid>(
                name: "student_user_id",
                schema: "communication",
                table: "announcement_replies",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql(
                "UPDATE communication.announcement_replies SET student_user_id = author_user_id;");

            migrationBuilder.CreateIndex(
                name: "ix_announcement_replies_announcement_id_student_user_id",
                schema: "communication",
                table: "announcement_replies",
                columns: new[] { "announcement_id", "student_user_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_announcement_replies_announcement_id_student_user_id",
                schema: "communication",
                table: "announcement_replies");

            migrationBuilder.DropColumn(
                name: "student_user_id",
                schema: "communication",
                table: "announcement_replies");

            migrationBuilder.CreateIndex(
                name: "ix_announcement_replies_author_user_id",
                schema: "communication",
                table: "announcement_replies",
                column: "author_user_id");
        }
    }
}
