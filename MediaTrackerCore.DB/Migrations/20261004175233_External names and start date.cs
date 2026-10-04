using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaTrackerCore.DB.Migrations
{
    /// <inheritdoc />
    public partial class Externalnamesandstartdate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "ExternalNames",
                table: "Titles",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            // AniList names were appended to AlternativeNames. Those of the current match move to
            // ExternalNames; those of any other candidate are leftovers of an earlier match and go.
            migrationBuilder.Sql("""
                UPDATE "Titles" t SET
                    "ExternalNames" = ARRAY(
                        SELECT n FROM unnest(t."AlternativeNames") n
                        WHERE n IN (
                            SELECT v.name FROM jsonb_array_elements(t."ResolutionCandidates") c,
                                LATERAL (VALUES (c->>'RomajiTitle'), (c->>'EnglishTitle')) v(name)
                            WHERE (c->>'AniListId')::int = t."ExternalIds_AniListId" AND v.name IS NOT NULL)),
                    "AlternativeNames" = ARRAY(
                        SELECT n FROM unnest(t."AlternativeNames") n
                        WHERE n NOT IN (
                            SELECT v.name FROM jsonb_array_elements(t."ResolutionCandidates") c,
                                LATERAL (VALUES (c->>'RomajiTitle'), (c->>'EnglishTitle')) v(name)
                            WHERE v.name IS NOT NULL));
                """);

            // The season is shown from the sources now, so the suffix the bot used to write goes.
            migrationBuilder.Sql("""
                UPDATE "Titles" SET "Name" = regexp_replace("Name", ',\s*\d+\s*сезон\s*$', '')
                WHERE "Name" ~ ',\s*\d+\s*сезон\s*$';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Names keep no season suffix: nothing reads it any more.
            migrationBuilder.Sql("""
                UPDATE "Titles" SET "AlternativeNames" = "AlternativeNames" || "ExternalNames";
                """);

            migrationBuilder.DropColumn(
                name: "ExternalNames",
                table: "Titles");
        }
    }
}
