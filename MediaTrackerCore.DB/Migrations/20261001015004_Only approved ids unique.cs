using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerCore.DB.Migrations
{
    /// <inheritdoc />
    public partial class Onlyapprovedidsunique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Titles_ExternalIds_AniListId",
                table: "Titles");

            migrationBuilder.CreateIndex(
                name: "IX_Titles_ExternalIds_AniListId",
                table: "Titles",
                column: "ExternalIds_AniListId",
                unique: true,
                filter: "\"ExternalIds_AniListId\" IS NOT NULL AND \"ExternalIds_State\" = 'Approved'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Titles_ExternalIds_AniListId",
                table: "Titles");

            migrationBuilder.CreateIndex(
                name: "IX_Titles_ExternalIds_AniListId",
                table: "Titles",
                column: "ExternalIds_AniListId",
                unique: true,
                filter: "\"ExternalIds_AniListId\" IS NOT NULL");
        }
    }
}
