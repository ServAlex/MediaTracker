using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerCore.DB.Migrations
{
    /// <inheritdoc />
    public partial class DropBackfillDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Left by migrations that added these columns to tables with rows; EF always writes them.
            migrationBuilder.Sql("ALTER TABLE \"BackgroundJobs\" ALTER COLUMN \"RequeueRequested\" DROP DEFAULT;");
            migrationBuilder.Sql("ALTER TABLE \"TitleSources\" ALTER COLUMN \"ParsedSeason\" DROP DEFAULT;");
            migrationBuilder.Sql("ALTER TABLE \"Titles\" ALTER COLUMN \"CreatedAt\" DROP DEFAULT;");
            migrationBuilder.Sql("ALTER TABLE \"Titles\" ALTER COLUMN \"ExternalIds_State\" DROP DEFAULT;");
            migrationBuilder.Sql("ALTER TABLE \"Titles\" ALTER COLUMN \"ExternalNames\" DROP DEFAULT;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE \"BackgroundJobs\" ALTER COLUMN \"RequeueRequested\" SET DEFAULT false;");
            migrationBuilder.Sql("ALTER TABLE \"TitleSources\" ALTER COLUMN \"ParsedSeason\" SET DEFAULT 0;");
            migrationBuilder.Sql("ALTER TABLE \"Titles\" ALTER COLUMN \"CreatedAt\" SET DEFAULT '-infinity';");
            migrationBuilder.Sql("ALTER TABLE \"Titles\" ALTER COLUMN \"ExternalIds_State\" SET DEFAULT '';");
            migrationBuilder.Sql("ALTER TABLE \"Titles\" ALTER COLUMN \"ExternalNames\" SET DEFAULT '{}';");
        }
    }
}
