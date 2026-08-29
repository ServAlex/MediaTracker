using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerCore.DB.Migrations
{
    /// <inheritdoc />
    public partial class Addedextidmatchingbagroundjobentities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "Names",
                table: "TitleSources",
                type: "text[]",
                nullable: false);

            migrationBuilder.AddColumn<int>(
                name: "ParsedSeason",
                table: "TitleSources",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Year",
                table: "TitleSources",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Titles",
                type: "text",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Titles",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255);

            migrationBuilder.AddColumn<string>(
                name: "AiringSeason",
                table: "Titles",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AiringYear",
                table: "Titles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Titles",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "ExternalIds_AniDbId",
                table: "Titles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExternalIds_AniListId",
                table: "Titles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalIds_ApprovedBy",
                table: "Titles",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExternalIds_MalId",
                table: "Titles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExternalIds_ResolvedAt",
                table: "Titles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalIds_State",
                table: "Titles",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ResolutionCandidates",
                table: "Titles",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SequelDepth",
                table: "Titles",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BackgroundJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: true),
                    State = table.Column<string>(type: "text", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    HeartbeatAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackgroundJobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeliveredToTelegramAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RawChannelPosts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TitleSourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChannelName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    Link = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    MessageId = table.Column<long>(type: "bigint", nullable: true),
                    ChannelId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RawChannelPosts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RawChannelPosts_TitleSources_TitleSourceId",
                        column: x => x.TitleSourceId,
                        principalTable: "TitleSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TitleMatchCandidates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TitleAId = table.Column<Guid>(type: "uuid", nullable: false),
                    TitleBId = table.Column<Guid>(type: "uuid", nullable: false),
                    Score = table.Column<int>(type: "integer", nullable: false),
                    Tier = table.Column<string>(type: "text", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Evidence = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TitleMatchCandidates", x => x.Id);
                    table.CheckConstraint("CK_TitleMatchCandidate_OrderedPair", "\"TitleAId\" < \"TitleBId\"");
                    table.ForeignKey(
                        name: "FK_TitleMatchCandidates_Titles_TitleAId",
                        column: x => x.TitleAId,
                        principalTable: "Titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TitleMatchCandidates_Titles_TitleBId",
                        column: x => x.TitleBId,
                        principalTable: "Titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TitleMatchVerdicts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TitleAId = table.Column<Guid>(type: "uuid", nullable: false),
                    TitleBId = table.Column<Guid>(type: "uuid", nullable: false),
                    Verdict = table.Column<string>(type: "text", nullable: false),
                    ScoreAtDecision = table.Column<int>(type: "integer", nullable: false),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DecidedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TitleMatchVerdicts", x => x.Id);
                    table.CheckConstraint("CK_TitleMatchVerdict_OrderedPair", "\"TitleAId\" < \"TitleBId\"");
                });

            migrationBuilder.CreateTable(
                name: "TitleMergeRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WinnerTitleId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoserTitleId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoserSnapshot = table.Column<string>(type: "jsonb", nullable: false),
                    ScoreAtMerge = table.Column<int>(type: "integer", nullable: false),
                    MergedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    MergedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TitleMergeRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TitleMergeRecords_Titles_WinnerTitleId",
                        column: x => x.WinnerTitleId,
                        principalTable: "Titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Titles_AiringYear_AiringSeason",
                table: "Titles",
                columns: new[] { "AiringYear", "AiringSeason" });

            migrationBuilder.CreateIndex(
                name: "IX_Titles_ExternalIds_AniListId",
                table: "Titles",
                column: "ExternalIds_AniListId",
                unique: true,
                filter: "\"ExternalIds_AniListId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Titles_Name",
                table: "Titles",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_BackgroundJobs_Kind_TargetId",
                table: "BackgroundJobs",
                columns: new[] { "Kind", "TargetId" },
                unique: true,
                filter: "\"State\" IN ('Pending', 'Running') AND \"TargetId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BackgroundJobs_State_NextAttemptAt",
                table: "BackgroundJobs",
                columns: new[] { "State", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_DeliveredToTelegramAt_CreatedAt",
                table: "Notifications",
                columns: new[] { "DeliveredToTelegramAt", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RawChannelPosts_TitleSourceId",
                table: "RawChannelPosts",
                column: "TitleSourceId");

            migrationBuilder.CreateIndex(
                name: "IX_TitleMatchCandidates_State_Score",
                table: "TitleMatchCandidates",
                columns: new[] { "State", "Score" });

            migrationBuilder.CreateIndex(
                name: "IX_TitleMatchCandidates_TitleAId_TitleBId",
                table: "TitleMatchCandidates",
                columns: new[] { "TitleAId", "TitleBId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TitleMatchCandidates_TitleBId",
                table: "TitleMatchCandidates",
                column: "TitleBId");

            migrationBuilder.CreateIndex(
                name: "IX_TitleMatchVerdicts_TitleAId_TitleBId",
                table: "TitleMatchVerdicts",
                columns: new[] { "TitleAId", "TitleBId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TitleMergeRecords_LoserTitleId",
                table: "TitleMergeRecords",
                column: "LoserTitleId");

            migrationBuilder.CreateIndex(
                name: "IX_TitleMergeRecords_WinnerTitleId",
                table: "TitleMergeRecords",
                column: "WinnerTitleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BackgroundJobs");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "RawChannelPosts");

            migrationBuilder.DropTable(
                name: "TitleMatchCandidates");

            migrationBuilder.DropTable(
                name: "TitleMatchVerdicts");

            migrationBuilder.DropTable(
                name: "TitleMergeRecords");

            migrationBuilder.DropIndex(
                name: "IX_Titles_AiringYear_AiringSeason",
                table: "Titles");

            migrationBuilder.DropIndex(
                name: "IX_Titles_ExternalIds_AniListId",
                table: "Titles");

            migrationBuilder.DropIndex(
                name: "IX_Titles_Name",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "Names",
                table: "TitleSources");

            migrationBuilder.DropColumn(
                name: "ParsedSeason",
                table: "TitleSources");

            migrationBuilder.DropColumn(
                name: "Year",
                table: "TitleSources");

            migrationBuilder.DropColumn(
                name: "AiringSeason",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "AiringYear",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "ExternalIds_AniDbId",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "ExternalIds_AniListId",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "ExternalIds_ApprovedBy",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "ExternalIds_MalId",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "ExternalIds_ResolvedAt",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "ExternalIds_State",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "ResolutionCandidates",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "SequelDepth",
                table: "Titles");

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "Titles",
                type: "integer",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Titles",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500);
        }
    }
}
