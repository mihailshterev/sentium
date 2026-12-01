using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sentium.Codex.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddKnowledgeChunkMetadataIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_knowledge_chunks_Metadata",
                schema: "codex",
                table: "knowledge_chunks",
                column: "Metadata")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "jsonb_path_ops" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_knowledge_chunks_Metadata",
                schema: "codex",
                table: "knowledge_chunks");
        }
    }
}
