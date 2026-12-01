using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Pgvector;

#nullable disable

namespace Sentium.Orbis.Data.Migrations
{
    /// <inheritdoc />
    public partial class IntroIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:vector", ",,");

            migrationBuilder.CreateTable(
                name: "article_intros",
                schema: "orbis",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    BookId = table.Column<Guid>(type: "uuid", nullable: false),
                    Path = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    Title = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Intro = table.Column<string>(type: "text", nullable: false),
                    IntroHash = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Embedding = table.Column<HalfVector>(type: "halfvec(768)", nullable: false),
                    EmbeddingModel = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_article_intros", x => x.Id);
                    table.ForeignKey(
                        name: "FK_article_intros_books_BookId",
                        column: x => x.BookId,
                        principalSchema: "orbis",
                        principalTable: "books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "intro_index_progress",
                schema: "orbis",
                columns: table => new
                {
                    BookId = table.Column<Guid>(type: "uuid", nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    NextOrdinal = table.Column<int>(type: "integer", nullable: false),
                    TotalArticles = table.Column<int>(type: "integer", nullable: false),
                    Indexed = table.Column<int>(type: "integer", nullable: false),
                    Reused = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_intro_index_progress", x => x.BookId);
                    table.ForeignKey(
                        name: "FK_intro_index_progress_books_BookId",
                        column: x => x.BookId,
                        principalSchema: "orbis",
                        principalTable: "books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_article_intros_BookId_Path",
                schema: "orbis",
                table: "article_intros",
                columns: new[] { "BookId", "Path" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_article_intros_Embedding",
                schema: "orbis",
                table: "article_intros",
                column: "Embedding")
                .Annotation("Npgsql:IndexMethod", "hnsw")
                .Annotation("Npgsql:IndexOperators", new[] { "halfvec_cosine_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_article_intros_EmbeddingModel",
                schema: "orbis",
                table: "article_intros",
                column: "EmbeddingModel");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "article_intros",
                schema: "orbis");

            migrationBuilder.DropTable(
                name: "intro_index_progress",
                schema: "orbis");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");
        }
    }
}
