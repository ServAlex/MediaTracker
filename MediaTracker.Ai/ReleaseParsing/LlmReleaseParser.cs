using System.ClientModel;
using System.Text;
using System.Text.Json;
using MediaTracker.Ai.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MediaTracker.Ai.ReleaseParsing;

/// <inheritdoc cref="IReleaseParser"/>
internal sealed class LlmReleaseParser : IReleaseParser
{
    private const string PromptName = "ReleaseParsing.md";

    private readonly IChatClient _chatClient;
    private readonly AiModuleOptions _options;
    private readonly RequestThrottle _throttle;
    private readonly ILogger<LlmReleaseParser> _logger;
    private readonly string _systemPrompt;

    public LlmReleaseParser(
        [FromKeyedServices(AiModuleKeys.ChatClient)] IChatClient chatClient,
        IOptions<AiModuleOptions> options,
        RequestThrottle throttle,
        ILogger<LlmReleaseParser> logger)
    {
        _chatClient = chatClient;
        _options = options.Value;
        _throttle = throttle;
        _logger = logger;
        _systemPrompt = PromptLoader.Load(PromptName);
    }

    public async Task<ParsedRelease?> ParseAsync(string channelName, string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(channelName);
        ArgumentNullException.ThrowIfNull(text);

        if (string.IsNullOrWhiteSpace(text)) return null;

        using var activity = AiTelemetry.Activities.StartActivity("parse release");

        // Tags are a regex problem, not an LLM problem. Extracting them up front and handing the
        // model a closed list means it can only *select*, never invent or reformat — which is what
        // makes "tags are preserved verbatim" a guarantee rather than an instruction.
        var candidateTags = TagExtractor.Extract(text);

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, _systemPrompt),
            new(ChatRole.User, BuildUserMessage(channelName, text, candidateTags))
        };

        var chatOptions = BuildChatOptions();
        var retries = 0;
        var upstreamRetries = 0;

        while (true)
        {
            await _throttle.WaitAsync(cancellationToken);

            try
            {
                var response = await _chatClient.GetResponseAsync<ReleaseParseResponse>(
                    messages, chatOptions, cancellationToken: cancellationToken);

                if (!response.TryGetResult(out var parsed) || parsed is null)
                {
                    // Reasoning models sometimes prepend <think> blocks even when reasoning is
                    // disabled; salvage the outermost JSON object before giving up.
                    parsed = TrySalvage(response.Text);
                    if (parsed is null)
                    {
                        _logger.LogWarning("Release parsing returned no parseable result for channel {Channel}.", channelName);
                        return null;
                    }
                }

                var validated = ParsedReleaseValidator.Validate(parsed, text, candidateTags);

                foreach (var warning in validated.Warnings)
                    _logger.LogDebug("Release parsing repaired output for {Channel}: {Warning}", channelName, warning);

                if (validated.Value.Names.Count == 0)
                {
                    _logger.LogInformation("Release parsing found no usable title for channel {Channel}.", channelName);
                    return null;
                }

                return validated.Value;
            }
            catch (OpenRouterUpstreamException ex) when (upstreamRetries < _options.MaxUpstreamRetries)
            {
                // Transient by nature: OpenRouter routes to a pool of providers, and the same
                // request usually succeeds on the next one. Short fixed delay rather than
                // exponential — this is a reroute, not congestion.
                upstreamRetries++;

                _logger.LogWarning(
                    "OpenRouter upstream failure for channel {Channel}; retrying ({Retry}/{Max}). {Message}",
                    channelName, upstreamRetries, _options.MaxUpstreamRetries, ex.Message);

                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
            catch (ClientResultException ex) when (ex.Status == 429 && retries < _options.MaxRateLimitRetries)
            {
                retries++;
                var penalty = RetryAfter(ex) ?? TimeSpan.FromSeconds(Math.Pow(2, retries) * 5);
                _logger.LogWarning(
                    "OpenRouter rate limit hit; backing off {Delay}s (retry {Retry}/{Max}).",
                    penalty.TotalSeconds, retries, _options.MaxRateLimitRetries);

                await _throttle.PenaliseAsync(penalty, cancellationToken);
            }
        }
    }

    private static TimeSpan? RetryAfter(ClientResultException ex)
    {
        try
        {
            var response = ex.GetRawResponse();
            if (response is not null &&
                response.Headers.TryGetValue("Retry-After", out var value) &&
                int.TryParse(value, out var seconds) &&
                seconds is > 0 and < 300)
            {
                return TimeSpan.FromSeconds(seconds);
            }
        }
        catch
        {
            // Header inspection is best-effort; fall back to exponential backoff.
        }

        return null;
    }

    private static ChatOptions BuildChatOptions() => new()
    {
        Temperature = 0f,
        MaxOutputTokens = 1024
    };

    private static string BuildUserMessage(string channelName, string text, IReadOnlyList<string> candidateTags)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<channel_name>");
        sb.AppendLine(channelName);
        sb.AppendLine("</channel_name>");
        sb.AppendLine();
        sb.AppendLine("<message>");
        sb.AppendLine(text);
        sb.AppendLine("</message>");
        sb.AppendLine();
        sb.AppendLine("<candidate_tags>");
        if (candidateTags.Count == 0)
            sb.AppendLine("(none)");
        else
            foreach (var tag in candidateTags)
                sb.AppendLine(tag);
        sb.AppendLine("</candidate_tags>");
        return sb.ToString();
    }

    /// <summary>Last-resort extraction of the outermost JSON object from a noisy response.</summary>
    private static ReleaseParseResponse? TrySalvage(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start) return null;

        try
        {
            return JsonSerializer.Deserialize<ReleaseParseResponse>(raw[start..(end + 1)]);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
