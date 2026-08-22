using System.Collections.Concurrent;

namespace MediaTracker.Ai.Infrastructure;

/// <summary>
/// Reads prompts embedded in this assembly. Embedding rather than copying content files means
/// consumers need no MSBuild plumbing, and a prompt can never go missing at runtime — the
/// trade-off is that editing a prompt requires a rebuild, which is correct for a library.
/// </summary>
internal static class PromptLoader
{
    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.Ordinal);

    public static string Load(string name) => Cache.GetOrAdd(name, static key =>
    {
        var assembly = typeof(PromptLoader).Assembly;
        var resourceName = $"MediaTracker.Ai.Prompts.{key}";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded prompt '{resourceName}' was not found. Available: " +
                string.Join(", ", assembly.GetManifestResourceNames()));

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });
}
