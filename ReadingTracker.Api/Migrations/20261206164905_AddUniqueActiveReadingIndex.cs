using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReadingTracker.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueActiveReadingIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Readings_UserId",
                table: "Readings");

            migrationBuilder.CreateIndex(
                name: "IX_Readings_UserId_BookId",
                table: "Readings",
                columns: new[] { "UserId", "BookId" },
                unique: true,
                filter: "\"Status\" <> 'Lido'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Readings_UserId_BookId",
                table: "Readings");

            migrationBuilder.CreateIndex(
                name: "IX_Readings_UserId",
                table: "Readings",
                column: "UserId");
        }
    }
}
