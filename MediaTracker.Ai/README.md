# MediaTracker.Ai

AI-backed domain operations for MediaTracker. Currently one: **release parsing** — a raw Telegram
channel post in, a `ParsedRelease` out.

A class library, not a service. Referenced directly by whichever project needs it. If a third
consumer appears it can be hosted behind its own Minimal API without changing its internals.

## Registration

```csharp
builder.Services.AddAiModule(builder.Configuration.GetSection(AiModuleOptions.SectionName));
```

or inline:

```csharp
builder.Services.AddAiModule(options =>
{
    options.ApiKey = builder.Configuration["OPENROUTER_API_KEY"]!;
    options.Model  = "nvidia/nemotron-3.5-super-vl:free";
});
```

Configuration (`Ai` section):

```json
{
  "Ai": {
    "Model": "nvidia/nemotron-3.5-super-vl:free",
    "FallbackModels": [],
    "RequestsPerMinute": 12,
    "MaxRateLimitRetries": 4,
    "RequireStructuredOutputProvider": false,
    "DisableReasoning": true,
    "Referer": "https://github.com/mediatracker",
    "Title": "MediaTracker"
  }
}
```

`ApiKey` comes from the environment (`Ai__ApiKey`, or bind it explicitly from
`OPENROUTER_API_KEY`) — a Compose `.env` in development, a Kubernetes Secret in production.
Options are validated with `ValidateOnStart`, so a missing key fails at startup rather than on
the first message.

## Usage

```csharp
public sealed class ReleaseHandler(IReleaseParser parser)
{
    public async Task HandleAsync(Message message, CancellationToken ct)
    {
        var release = await parser.ParseAsync(message.Chat.Title ?? "", message.Text ?? "", ct);
        if (release is null) return;   // not a release post

        var displayName = release.Season > 1
            ? $"{release.PrimaryName}, {release.Season} сезон"
            : release.PrimaryName;
    }
}
```

`ParseAsync` returns `null` when the message yields no usable title. That is the "not a release
post" case, not an error — callers should skip rather than log a failure.

## What it registers

| Service | Lifetime | Notes |
|---|---|---|
| `IReleaseParser` | Singleton | The type callers parse with |
| `IRequestQuota` | Singleton | The account's free-model requests left today, from OpenRouter's `/key`, which costs none |
| `RequestThrottle` | Singleton | One gate for the module — OpenRouter's free-model limit is per **account**, not per model |
| `IChatClient` | Keyed singleton | Keyed on `AiModuleKeys.ChatClient` so this module never replaces an `IChatClient` the host app owns |

All registrations use `TryAdd`, so a host can substitute any of them.

## Pipeline

```
raw text
  → TagExtractor            regex; @channel variants collapsed, SUB duplicates dropped
  → RequestThrottle         shared per-minute gate
  → LLM                     text + candidate tag list in, ParsedRelease out
  → ParsedReleaseValidator  tidy → ground/snap → collapse short forms → sort → recover tags
```

Deterministic work is done in C#, not by the model. The validator:

1. **Tidies** — strips trailing punctuation and season markers from each name.
2. **Grounds or snaps** — a name must normalize-match the body or a kept tag. A near miss is
   snapped to the source spelling rather than dropped, which repairs the common failure where a
   model re-spells a Ukrainian name in Russian orthography (`Заснежена` → `Засніжена`). Tags are
   tried first; the body pass uses a tighter tolerance because it offers far more candidate spans.
3. **Collapses short forms** — a name contained in another is the same name abbreviated.
4. **Sorts by language** — Cyrillic before Latin covers ukr/rus > en/jp outright; `їієґ` vs
   `ыэъё` separates Ukrainian from Russian. Latin names keep the model's relative order.
5. **Recovers tags** — a candidate tag whose text is contained in a surviving name is re-added if
   the model dropped it. Precision-safe: an unrelated tag is never a substring of the title.

Every repair is logged at `Debug`. A rising volume of those logs is the signal that the prompt or
the model needs attention, since the output will still look correct.

## OpenRouter-only body fields

`provider`, `reasoning` and `models` are not modelled by Microsoft.Extensions.AI. They are
injected by `OpenRouterBodyPolicy`, a `PipelinePolicy` that rewrites the serialized request JSON
before it goes out.

The obvious alternative is `ChatCompletionOptions.Patch`, and it is cleaner to read — but
System.ClientModel marks `JsonPatch` `[Experimental("SCME0001")]`, so it compiles only behind a
suppression and may be removed. The policy produces the identical wire format with no experimental
surface, at the cost of one JSON parse and re-serialize per request — nothing next to an LLM round
trip. **This library contains no `#pragma warning disable` and no `[Experimental]` attribute.**

Worth knowing why `[Experimental("SCME0001")]` on your own members is the wrong fix if you meet
this diagnostic elsewhere: the attribute does not silence the warning, it *relocates* it to
callers. It would climb from `BuildChatOptions` to `ParseAsync` to `IReleaseParser` and out onto
the bot's call sites, publishing an implementation detail as part of the library's contract.

## Prompts

Embedded resources under `Prompts/`, loaded by `PromptLoader` and cached. Editing one requires a
rebuild — correct for a library, and it means a prompt can never go missing at runtime.

## Model selection

Chosen against a labelled eval set (`MediaTracker.Ai.Eval`, outside the solution). Keep the slug
in configuration: free endpoints churn, and `google/gemma-4-31b-it:free` does not advertise
`structured_outputs` at all — only the 26b variant does.

**Leave `RequireStructuredOutputProvider` false for `:free` slugs.** It sends
`provider: { require_parameters: true }`, which restricts routing to endpoints supporting *every*
parameter in the request; a free slug is pinned to one endpoint, so a single unsupported parameter
means `HTTP 404 — No endpoints found that can handle the requested parameters` on every call.
OpenRouter already treats `response_format` as a soft routing preference by default.
