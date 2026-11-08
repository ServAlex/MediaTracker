using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerTelegramBot.DB.Migrations
{
    /// <summary>CatchingUp is inserted before Completed, so stored roles from Completed on move up one.</summary>
    [DbContext(typeof(BotContext))]
    [Migration("20261108120000_Catching up chat role")]
    public partial class Catchingupchatrole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "ChatConfigs" SET "Role" = "Role" + 1 WHERE "Role" >= 4;""");
            // Cached buttons hold statuses as numbers too; they would set the one before.
            migrationBuilder.Sql("""DELETE FROM "CallbackDataCache";""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "ChatConfigs" SET "Role" = 0 WHERE "Role" = 4;""");
            migrationBuilder.Sql("""UPDATE "ChatConfigs" SET "Role" = "Role" - 1 WHERE "Role" > 4;""");
            migrationBuilder.Sql("""DELETE FROM "CallbackDataCache";""");
        }
    }
}
