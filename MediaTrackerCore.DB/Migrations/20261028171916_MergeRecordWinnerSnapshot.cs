using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerCore.DB.Migrations
{
    /// <inheritdoc />
    public partial class MergeRecordWinnerSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TitleMergeRecords_Titles_WinnerTitleId",
                table: "TitleMergeRecords");

            migrationBuilder.AddColumn<string>(
                name: "WinnerSnapshot",
                table: "TitleMergeRecords",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WinnerSnapshot",
                table: "TitleMergeRecords");

            migrationBuilder.AddForeignKey(
                name: "FK_TitleMergeRecords_Titles_WinnerTitleId",
                table: "TitleMergeRecords",
                column: "WinnerTitleId",
                principalTable: "Titles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
