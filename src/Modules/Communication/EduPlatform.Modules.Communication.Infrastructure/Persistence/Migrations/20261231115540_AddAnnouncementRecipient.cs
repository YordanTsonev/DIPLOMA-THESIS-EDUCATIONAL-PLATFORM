using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduPlatform.Modules.Communication.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnnouncementRecipient : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "recipient_name",
                schema: "communication",
                table: "announcements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "recipient_user_id",
                schema: "communication",
                table: "announcements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_announcements_recipient_user_id",
                schema: "communication",
                table: "announcements",
                column: "recipient_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_announcements_recipient_user_id",
                schema: "communication",
                table: "announcements");

            migrationBuilder.DropColumn(
                name: "recipient_name",
                schema: "communication",
                table: "announcements");

            migrationBuilder.DropColumn(
                name: "recipient_user_id",
                schema: "communication",
                table: "announcements");
        }
    }
}
