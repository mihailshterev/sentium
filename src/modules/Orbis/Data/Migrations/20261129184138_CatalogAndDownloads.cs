using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sentium.Orbis.Data.Migrations
{
    /// <inheritdoc />
    public partial class CatalogAndDownloads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ChecksumFailed",
                schema: "orbis",
                table: "books",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastVerifiedAt",
                schema: "orbis",
                table: "books",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "catalog_entries",
                schema: "orbis",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Flavour = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Title = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Summary = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    Language = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Category = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Tags = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    ArticleCount = table.Column<int>(type: "integer", nullable: false),
                    MediaCount = table.Column<int>(type: "integer", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: true),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Meta4Url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    IllustrationPath = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    Illustration = table.Column<byte[]>(type: "bytea", nullable: true),
                    SeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "catalog_state",
                schema: "orbis",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    RefreshedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastError = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    EntryCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_state", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "downloads",
                schema: "orbis",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CatalogEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Flavour = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Title = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Language = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: true),
                    Meta4Url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    TotalBytes = table.Column<long>(type: "bigint", nullable: false),
                    DownloadedBytes = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    IsUpdate = table.Column<bool>(type: "boolean", nullable: false),
                    RequestedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_downloads", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_catalog_entries_Category",
                schema: "orbis",
                table: "catalog_entries",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_entries_Language",
                schema: "orbis",
                table: "catalog_entries",
                column: "Language");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_entries_Name_Flavour",
                schema: "orbis",
                table: "catalog_entries",
                columns: new[] { "Name", "Flavour" });

            migrationBuilder.CreateIndex(
                name: "IX_downloads_Name_Flavour",
                schema: "orbis",
                table: "downloads",
                columns: new[] { "Name", "Flavour" });

            migrationBuilder.CreateIndex(
                name: "IX_downloads_State_CreatedAt",
                schema: "orbis",
                table: "downloads",
                columns: new[] { "State", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "catalog_entries",
                schema: "orbis");

            migrationBuilder.DropTable(
                name: "catalog_state",
                schema: "orbis");

            migrationBuilder.DropTable(
                name: "downloads",
                schema: "orbis");

            migrationBuilder.DropColumn(
                name: "ChecksumFailed",
                schema: "orbis",
                table: "books");

            migrationBuilder.DropColumn(
                name: "LastVerifiedAt",
                schema: "orbis",
                table: "books");
        }
    }
}
