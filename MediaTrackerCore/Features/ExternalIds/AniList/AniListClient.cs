using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerCore.Infrastructure.Http;
using Microsoft.Extensions.Options;

namespace MediaTrackerCore.Features.ExternalIds.AniList;

/// <inheritdoc cref="IAniListClient"/>
public sealed class AniListClient(
    HttpClient httpClient,
    RequestThrottle throttle,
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
        var response = await SendAsync<MediaResponse>(
            AniListQueries.MediaWithRelations,
            new { id },
            cancellationToken);

        return response?.Media;
    }

    public async Task<int?> GetSequelDepthAsync(int id, CancellationToken cancellationToken = default)
    {
        // AniList's relation graph can contain cycles, and long franchises are genuinely deep
        // (Attack on Titan reaches 6). Track visited ids and cap the walk.
        var visited = new HashSet<int>();
        var current = id;
        var depth = 1;

        while (depth <= _options.MaxSequelDepth)
        {
            if (!visited.Add(current))
            {
                logger.LogWarning("Cycle in AniList relations at {MediaId}; stopping prequel walk.", current);
                return depth;
            }

            var media = await GetWithRelationsAsync(current, cancellationToken);

            var prequel = media?.Relations?.Edges
                .FirstOrDefault(e =>
                    string.Equals(e.RelationType, "PREQUEL", StringComparison.OrdinalIgnoreCase) &&
                    // Only TV entries count toward the ordinal. Specials, OVAs and movies sit in
                    // the chain but nobody numbers seasons through them.
                    string.Equals(e.Node?.Format, "TV", StringComparison.OrdinalIgnoreCase))
                ?.Node;

            if (prequel is null) return depth;

            current = prequel.Id;
            depth++;
        }

        logger.LogWarning("Prequel walk from {MediaId} exceeded depth cap {Cap}.", id, _options.MaxSequelDepth);
        return null;
    }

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
