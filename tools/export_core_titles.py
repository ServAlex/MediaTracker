#!/usr/bin/env python3
"""Exports Core's titles with their sources as test data, so labelled cases outlive a dropped database.

Usage: python3 tools/export_core_titles.py OUTPUT.json
ApprovedBy is left out: it holds a Telegram user id.
"""
import json
import subprocess
import sys

QUERY = """
-- Ordered by the first source: titles created before 2026-10-02 have no CreatedAt
select coalesce(jsonb_agg(t order by t->'sources'->0->>'registeredDate'), '[]'::jsonb) from (
  select jsonb_build_object(
    'id', t."Id",
    'name', t."Name",
    'alternativeNames', t."AlternativeNames",
    'status', t."Status",
    'tags', t."Tags",
    'externalIds', jsonb_build_object(
      'aniListId', t."ExternalIds_AniListId",
      'malId', t."ExternalIds_MalId",
      'aniDbId', t."ExternalIds_AniDbId",
      'state', t."ExternalIds_State"),
    'airingSeason', t."AiringSeason",
    'airingYear', t."AiringYear",
    'sequelDepth', t."SequelDepth",
    'resolutionCandidates', t."ResolutionCandidates",
    'createdAt', nullif(t."CreatedAt", '-infinity'),
    'sources', (
      select coalesce(jsonb_agg(jsonb_build_object(
        'id', s."Id",
        'isPrimary', s."IsPrimary",
        'releaserName', s."ReleaserName",
        'channelId', s."ChannelId",
        'link', s."Link",
        'names', s."Names",
        'parsedSeason', s."ParsedSeason",
        'year', s."Year",
        'tags', s."Tags",
        'originalDate', s."OriginalDate",
        'registeredDate', s."RegisteredDate",
        'postText', s."PostText") order by s."RegisteredDate"), '[]'::jsonb)
      from "TitleSources" s where s."TitleId" = t."Id")
  ) t
  from "Titles" t
) titles(t);
"""

def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)

    raw = subprocess.run(
        ["docker", "compose", "exec", "-T", "core_db",
         "psql", "-U", "postgres", "-d", "MediaTrackerCore", "-At", "-c", QUERY],
        check=True, capture_output=True, text=True).stdout

    titles = json.loads(raw)
    with open(sys.argv[1], "w", encoding="utf-8") as f:
        json.dump(titles, f, ensure_ascii=False, indent=2)
        f.write("\n")

    print(f"{len(titles)} titles, {sum(len(t['sources']) for t in titles)} sources -> {sys.argv[1]}")

if __name__ == "__main__":
    main()
