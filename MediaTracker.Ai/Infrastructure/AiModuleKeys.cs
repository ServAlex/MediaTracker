namespace MediaTracker.Ai.Infrastructure;

/// <summary>Service keys used by the AI module's internal registrations.</summary>
public static class AiModuleKeys
{
    /// <summary>
    /// Key for the module's <c>IChatClient</c>. Keyed rather than plain so that registering this
    /// module never replaces an <c>IChatClient</c> the host application registered for itself.
    /// </summary>
    public const string ChatClient = "MediaTracker.Ai";
}
