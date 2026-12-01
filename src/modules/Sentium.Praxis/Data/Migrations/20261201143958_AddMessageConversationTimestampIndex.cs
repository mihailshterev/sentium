using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sentium.Praxis.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMessageConversationTimestampIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Messages_ConversationId",
                schema: "praxis",
                table: "Messages");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_ConversationId_Timestamp",
                schema: "praxis",
                table: "Messages",
                columns: new[] { "ConversationId", "Timestamp" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Messages_ConversationId_Timestamp",
                schema: "praxis",
                table: "Messages");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_ConversationId",
                schema: "praxis",
                table: "Messages",
                column: "ConversationId");
        }
    }
}
