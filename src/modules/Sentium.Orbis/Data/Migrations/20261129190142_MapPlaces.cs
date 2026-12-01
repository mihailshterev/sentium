using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sentium.Orbis.Data.Migrations
{
    /// <inheritdoc />
    public partial class MapPlaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_article_intros_Latitude_Longitude",
                schema: "orbis",
                table: "article_intros",
                columns: new[] { "Latitude", "Longitude" },
                filter: "\"Latitude\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_article_intros_Latitude_Longitude",
                schema: "orbis",
                table: "article_intros");
        }
    }
}
