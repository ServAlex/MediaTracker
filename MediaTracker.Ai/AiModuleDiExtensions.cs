using System.ClientModel;
using System.ClientModel.Primitives;
using MediaTracker.Ai.Infrastructure;
using MediaTracker.Ai.ReleaseParsing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;

namespace MediaTracker.Ai;

public static class AiModuleDiExtensions
{
    /// <summary>
    /// Registers the AI module and its domain operations (currently <see cref="IReleaseParser"/>).
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddAiModule(builder.Configuration.GetSection(AiModuleOptions.SectionName));
    /// </code>
    /// </example>
    public static IServiceCollection AddAiModule(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(section);

        services.AddOptions<AiModuleOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.AddAiModuleCore();
    }

    /// <summary>
    /// Registers the AI module with inline configuration.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddAiModule(options =>
    /// {
    ///     options.ApiKey = builder.Configuration["OPENROUTER_API_KEY"]!;
    ///     options.Model  = "nvidia/nemotron-3-super-120b-a12b:free";
    /// });
    /// </code>
    /// </example>
    public static IServiceCollection AddAiModule(this IServiceCollection services, Action<AiModuleOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<AiModuleOptions>()
            .Configure(configure)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.AddAiModuleCore();
    }

    private static IServiceCollection AddAiModuleCore(this IServiceCollection services)
    {
        services.AddLogging();

        // One gate for the whole module: OpenRouter's free-model rate limit is per account,
        // not per model, so a per-client limiter would not actually hold the line.
        services.TryAddSingleton(sp =>
            new RequestThrottle(sp.GetRequiredService<IOptions<AiModuleOptions>>().Value.RequestsPerMinute));

        // Keyed, so registering this module never hijacks an IChatClient the host app owns.
        services.TryAddKeyedSingleton<IChatClient>(AiModuleKeys.ChatClient, (sp, _) =>
        {
            var options = sp.GetRequiredService<IOptions<AiModuleOptions>>().Value;

            var clientOptions = new OpenAIClientOptions
            {
                Endpoint = options.BaseUrl,
                NetworkTimeout = options.Timeout
            };

            var headers = new Dictionary<string, string>();
            if (!string.IsNullOrWhiteSpace(options.Referer)) headers["HTTP-Referer"] = options.Referer;
            if (!string.IsNullOrWhiteSpace(options.Title)) headers["X-Title"] = options.Title;

            if (headers.Count > 0)
                clientOptions.AddPolicy(new OpenRouterHeaderPolicy(headers), PipelinePosition.PerCall);

            // OpenRouter-only body fields (provider / reasoning / models). Injected by rewriting
            // the serialized request JSON rather than through ChatCompletionOptions.Patch, which
            // is [Experimental("SCME0001")]. Same wire format, no experimental surface.
            var extraFields = OpenRouterBodyPolicy.BuildFields(options);
            if (extraFields.Count > 0)
                clientOptions.AddPolicy(new OpenRouterBodyPolicy(extraFields), PipelinePosition.PerCall);

            // PerTry: a provider failure is per-attempt, and every attempt's body needs checking.
            // Without this, OpenRouter's HTTP-200 error bodies reach the SDK's mapper and surface
            // as ArgumentOutOfRangeException from ChatCompletion.Role.
            clientOptions.AddPolicy(new OpenRouterResponsePolicy(), PipelinePosition.PerTry);

            var chatClient = new ChatClient(options.Model, new ApiKeyCredential(options.ApiKey), clientOptions);

            return new ChatClientBuilder(chatClient.AsIChatClient())
                .UseLogging(sp.GetRequiredService<ILoggerFactory>())
                .Build();
        });

        services.TryAddSingleton<IReleaseParser, LlmReleaseParser>();

        return services;
    }
}
