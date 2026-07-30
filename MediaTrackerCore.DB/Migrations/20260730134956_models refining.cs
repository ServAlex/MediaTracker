using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerCore.DB.Migrations
{
    /// <inheritdoc />
    public partial class modelsrefining : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChannelName",
                table: "TitleSources");

            migrationBuilder.DropColumn(
                name: "PostLink",
                table: "TitleSources");

            migrationBuilder.RenameColumn(
                name: "ForwardedDate",
                table: "TitleSources",
                newName: "RegisteredDate");

            migrationBuilder.RenameColumn(
                name: "StartDate",
                table: "Titles",
                newName: "AiringStartDate");

            migrationBuilder.AlterColumn<DateTime>(
                name: "OriginalDate",
                table: "TitleSources",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<string>(
                name: "ChannelId",
                table: "TitleSources",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "Link",
                table: "TitleSources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReleaserName",
                table: "TitleSources",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Link",
                table: "TitleSources");

            migrationBuilder.DropColumn(
                name: "ReleaserName",
                table: "TitleSources");

            migrationBuilder.RenameColumn(
                name: "RegisteredDate",
                table: "TitleSources",
                newName: "ForwardedDate");

            migrationBuilder.RenameColumn(
                name: "AiringStartDate",
                table: "Titles",
                newName: "StartDate");

            migrationBuilder.AlterColumn<DateTime>(
                name: "OriginalDate",
                table: "TitleSources",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ChannelId",
                table: "TitleSources",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChannelName",
                table: "TitleSources",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PostLink",
                table: "TitleSources",
                type: "text",
                nullable: false,
                defaultValue: "");
        }
    }
}
