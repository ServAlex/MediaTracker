using System.Text.Json.Serialization;

namespace MediaTrackerCore.Features.ExternalIdFeature.ArmServer;

/// <summary>
/// arm-server's id mapping. Only the three ids MediaTracker links to are modelled; the service
/// returns several more.
/// </summary>
public sealed record ArmIds
{
    [JsonPropertyName("anilist")] public int? AniList { get; init; }
    [JsonPropertyName("myanimelist")] public int? MyAnimeList { get; init; }
    [JsonPropertyName("anidb")] public int? AniDb { get; init; }
}
