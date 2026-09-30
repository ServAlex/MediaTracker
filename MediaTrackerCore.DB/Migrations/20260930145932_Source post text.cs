using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerCore.DB.Migrations
{
    /// <inheritdoc />
    public partial class Sourceposttext : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PostText",
                table: "TitleSources",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PostText",
                table: "TitleSources");
        }
    }
}
