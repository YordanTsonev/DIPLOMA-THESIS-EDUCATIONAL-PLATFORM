using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Pgvector;

#nullable disable

namespace EduPlatform.Modules.Intelligence.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialIntelligenceSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "intelligence");

            migrationBuilder.CreateTable(
                name: "material_chunks",
                schema: "intelligence",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    teaching_assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    index = table.Column<int>(type: "integer", nullable: false),
                    content = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    page_number = table.Column<int>(type: "integer", nullable: true),
                    embedding = table.Column<Vector>(type: "vector(1024)", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_material_chunks", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_material_chunks_material_id_index",
                schema: "intelligence",
                table: "material_chunks",
                columns: new[] { "material_id", "index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_material_chunks_teaching_assignment_id",
                schema: "intelligence",
                table: "material_chunks",
                column: "teaching_assignment_id");

            migrationBuilder.Sql(
                "CREATE INDEX ix_material_chunks_embedding ON intelligence.material_chunks "
                + "USING hnsw (embedding vector_cosine_ops)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS intelligence.ix_material_chunks_embedding");

            migrationBuilder.DropTable(
                name: "material_chunks",
                schema: "intelligence");
        }
    }
}
