using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerCore.Infrastructure.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace MediaTrackerCore.Features.ExternalIdFeature.AniList;

/// <inheritdoc cref="IAniListClient"/>
public sealed class AniListClient(
    HttpClient httpClient,
    RequestThrottle throttle,
    IMemoryCache cache,
    IOptions<ExternalIdOptions> options,
    ILogger<AniListClient> logger) : IAniListClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ExternalIdOptions _options = options.Value;

    public async Task<IReadOnlyList<AniListMedia>> SearchAsync(string search, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(search)) return [];

        var response = await SendAsync<PageResponse>(
            AniListQueries.Search,
            new { search, perPage = _options.ResultsPerSearch },
            cancellationToken);

        return response?.Page?.Media ?? [];
    }

    public async Task<AniListMedia?> GetWithRelationsAsync(int id, CancellationToken cancellationToken = default)
    {
        // Cached because sequel candidates share a chain by construction: a search for "Jidou
        // Hanbaiki" returns seasons 1, 2 and 3, and walking season 3 already fetches the other
        // two. Without this every candidate re-walks the same entries — six requests for that
        // franchise instead of three, and roughly twenty instead of eight for Attack on Titan.
        //
        // Keyed by AniList id, not by our Title id: depth is a property of their entry, and we do
        // not yet know which candidate is ours while we are still scoring them.
        if (cache.TryGetValue(RelationsKey(id), out AniListMedia? cached))
            return cached;

        var response = await SendAsync<MediaResponse>(
            AniListQueries.MediaWithRelations,
            new { id },
            cancellationToken);

        // Relations change rarely — new entries appear at the start of a season, existing links
        // effectively never move — so a long TTL is safe and a stale answer is recoverable by
        // re-running resolution.
        cache.Set(RelationsKey(id), response?.Media, _options.MediaCacheDuration);

        return response?.Media;
    }

    public async Task<SequelDepth?> GetSequelDepthAsync(
        int id,
        int? countCap = null,
        CancellationToken cancellationToken = default)
    {
        var current = await GetWithRelationsAsync(id, cancellationToken);

        // "Which season is this" is meaningless for a movie or a special, and answering anyway
        // produces noise: the Attack on Titan specials would otherwise report depths of 1 and 7
        // depending on where they happen to sit in the chain.
        if (!IsSeason(current?.Format)) return null;

        // AniList's relation graph can contain cycles, and long franchises are genuinely deep
        // (Attack on Titan reaches 6). Track visited ids and cap the traversal.
        var visited = new HashSet<int>();
        var depth = 0;

        while (current is not null && visited.Count <= _options.MaxSequelDepth)
        {
            if (!visited.Add(current.Id))
            {
                logger.LogWarning("Cycle in AniList relations at {MediaId}; stopping prequel walk.", current.Id);
                return new SequelDepth(depth, IsExact: false);
            }

            if (IsSeason(current.Format)) depth++;

            // Once the count exceeds what the caller cares about, the comparison it wanted is
            // already settled — every further hop is a query spent confirming an answer we have.
            if (countCap is { } cap && depth > cap)
                return new SequelDepth(depth, IsExact: false);

            var prequels = current.Relations?.Edges
                .Where(e => string.Equals(e.RelationType, "PREQUEL", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Node)
                .Where(n => n is not null)
                .ToList() ?? [];

            if (prequels.Count == 0) return new SequelDepth(depth, IsExact: true);

            // Traverse through specials and OVAs rather than stopping at them — they sit in the
            // chain but are not seasons. Uma Musume S3's immediate prequel is a special, and
            // filtering the walk to TV entries reported it as season 1.
            var next = prequels.FirstOrDefault(n => IsSeason(n!.Format)) ?? prequels[0];

            current = await GetWithRelationsAsync(next!.Id, cancellationToken);
        }

        logger.LogWarning("Prequel walk from {MediaId} exceeded depth cap {Cap}.", id, _options.MaxSequelDepth);
        return depth > 0 ? new SequelDepth(depth, IsExact: false) : null;
    }

    /// <summary>
    /// Cache key for one AniList entry's relations. Namespaced because <c>IMemoryCache</c> is
    /// shared process-wide — a bare integer would collide with any other feature caching by id.
    /// </summary>
    private static string RelationsKey(int id) => $"anilist:relations:{id}";

    /// <summary>Only TV entries are numbered as seasons. Movies, specials and OVAs are not.</summary>
    private static bool IsSeason(string? format) =>
        string.Equals(format, "TV", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(format, "TV_SHORT", StringComparison.OrdinalIgnoreCase);

    private async Task<T?> SendAsync<T>(string query, object variables, CancellationToken cancellationToken)
        where T : class
    {
        var attempt = 0;

        while (true)
        {
            await throttle.WaitAsync(cancellationToken);

            using var response = await httpClient.PostAsJsonAsync(
                string.Empty,
                new GraphQlRequest(query, variables),
                Json,
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < _options.MaxRateLimitRetries)
            {
                attempt++;

                // AniList sends Retry-After (seconds) alongside a one-minute timeout. Honour it
                // rather than guessing, and push the shared gate back so concurrent work waits too.
                var delay = response.Headers.RetryAfter?.Delta
                            ?? TimeSpan.FromSeconds(response.Headers.RetryAfter?.Date is { } date
                                ? Math.Max(1, (date - DateTimeOffset.UtcNow).TotalSeconds)
                                : 60);

                logger.LogWarning("AniList rate limited; waiting {Delay}s (retry {Attempt}).", delay.TotalSeconds, attempt);
                await throttle.PenaliseAsync(delay, cancellationToken);
                continue;
            }

            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<GraphQlResponse<T>>(Json, cancellationToken);

            // GraphQL reports failures in the body, sometimes alongside HTTP 200. Treat a populated
            // errors array as a failure so the job's retry logic sees it.
            if (payload?.Errors is { Count: > 0 } errors)
            {
                var message = string.Join("; ", errors.Select(e => e.Message));
                throw new InvalidOperationException($"AniList returned errors: {message}");
            }

            return payload?.Data;
        }
    }

    private sealed record GraphQlRequest(
        [property: JsonPropertyName("query")] string Query,
        [property: JsonPropertyName("variables")] object Variables);

    private sealed record GraphQlResponse<T>(
        [property: JsonPropertyName("data")] T? Data,
        [property: JsonPropertyName("errors")] IReadOnlyList<GraphQlError>? Errors);

    private sealed record GraphQlError([property: JsonPropertyName("message")] string Message);

    private sealed record PageResponse([property: JsonPropertyName("Page")] MediaPage? Page);
    private sealed record MediaPage([property: JsonPropertyName("media")] IReadOnlyList<AniListMedia> Media);
    private sealed record MediaResponse([property: JsonPropertyName("Media")] AniListMedia? Media);
}
