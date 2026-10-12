namespace MediaTrackerCore.Features.ExternalIdFeature.AniList;

internal static class AniListQueries
{
    private const string MediaFields = """
        id
        idMal
        title { romaji english native }
        synonyms
        format
        season
        seasonYear
        episodes
        startDate { year month day }
        """;

    public const string Search = $$"""
        query ($search: String, $perPage: Int) {
          Page(page: 1, perPage: $perPage) {
            media(search: $search, type: ANIME, sort: SEARCH_MATCH) {
              {{MediaFields}}
            }
          }
        }
        """;

    /// <summary>
    /// One entry plus its prequel edges. Walking these is the only way to get an ordinal season
    /// position: AniList models seasons as separate entries linked by relations, not as a field.
    /// </summary>
    public const string MediaWithRelations = $$"""
        query ($id: Int) {
          Media(id: $id, type: ANIME) {
            {{MediaFields}}
            relations {
              edges {
                relationType
                node { id format title { romaji english } }
              }
            }
          }
        }
        """;
}
