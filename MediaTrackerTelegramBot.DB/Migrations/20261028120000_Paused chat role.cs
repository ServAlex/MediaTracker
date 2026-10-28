using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerTelegramBot.DB.Migrations
{
    /// <summary>Paused is inserted before Dropped, so stored roles from Dropped on move up one.</summary>
    [DbContext(typeof(BotContext))]
    [Migration("20261028120000_Paused chat role")]
    public partial class Pausedchatrole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "ChatConfigs" SET "Role" = "Role" + 1 WHERE "Role" >= 5;""");
            // Cached buttons hold statuses as numbers too; they would set the one after.
            migrationBuilder.Sql("""DELETE FROM "CallbackDataCache";""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "ChatConfigs" SET "Role" = 0 WHERE "Role" = 5;""");
            migrationBuilder.Sql("""UPDATE "ChatConfigs" SET "Role" = "Role" - 1 WHERE "Role" > 5;""");
            migrationBuilder.Sql("""DELETE FROM "CallbackDataCache";""");
        }
    }
}
