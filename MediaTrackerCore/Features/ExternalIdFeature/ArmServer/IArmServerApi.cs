using Refit;

namespace MediaTrackerCore.Features.ExternalIdFeature.ArmServer;

/// <summary>
/// Local cross-reference service mapping an AniList id to MAL, AniDB and others.
/// </summary>
/// <remarks>
/// <para>
/// Exists so AniDB's own API is never called. AniDB bans clients that request the same dataset
/// more than once a day and throttles to one page per two seconds, which makes it unusable as a
/// resolver; arm-server serves the same ids from a local copy of Fribb's anime-lists, refreshed
/// daily.
/// </para>
/// <para>
/// Consumed via <c>AddRefitGeneratedClient</c>, matching <c>ICoreApi</c> — no reflection request
/// builder at runtime. Parameter names match the query-string keys exactly so the method generates
/// inline; watch for RF006 in the build output if this signature changes.
/// </para>
/// </remarks>
public interface IArmServerApi
{
    /// <summary>
    /// Looks up all known ids for one source id.
    /// </summary>
    /// <remarks>
    /// arm-server returns HTTP 200 with a <c>null</c> body when nothing matches — it does not 404.
    /// The nullable return type is that behaviour, not defensiveness.
    /// </remarks>
    [Get("/api/v2/ids")]
    Task<ArmIds?> GetIdsAsync(string source, int id, CancellationToken cancellationToken = default);
}
