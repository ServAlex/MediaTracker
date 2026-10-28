# AI Integration — Decisions

Companion to `project-overview.md`. Covers the LLM-backed features of MediaTracker.

## Purpose

Provide AI-backed operations to the rest of the solution. The first operation is **release parsing**: a raw Telegram channel post (free text) in, a structured `ParsedRelease` out. More operations are expected later.

## Component: `MediaTracker.Ai`

A **class library**, not a service. Referenced directly by whichever project needs it — the Telegram bot today, possibly `Core` later.

Rationale: an in-process library avoids a second container, a network hop, and a duplicated set of secrets, while keeping a clean seam. If a third consumer appears (e.g. the React frontend needs parsing directly), the library can be hosted behind its own Minimal API without changing its internals — a hosting change, not a rewrite.

### Public surface

The library exposes **domain operations**, never LLM primitives. There is no `IAiService.CompleteAsync<T>(systemPrompt, userPrompt)` — that shape leaks prompts to call sites and makes model changes an audit of the whole solution.

```csharp
public interface IReleaseParser
{
    Task<ParsedRelease?> ParseAsync(string channelName, string text, CancellationToken ct = default);
}
```

Prompts, JSON schema, model slug, retry policy, and post-validation all live inside the library. Consumers see a record in, a record out.

`null` means "no usable title" — the *not a release post* case, which callers skip rather than treat as an error. Validator repairs are logged at `Debug` rather than returned: a caller has no use for them, and a test or eval harness can capture them through `ILogger`.

### Internal layout

One folder per operation, so operation #2 doesn't require a framework. `ReleaseParsing/` holds the operation: `IReleaseParser` (the only surface callers touch), the result type, the LLM-backed parser and the deterministic stages either side of the model (`TagExtractor` before, `ParsedReleaseValidator` after). `Infrastructure/` holds what any operation shares — the OpenRouter HTTP policies, the per-minute throttle, the prompt loader. Prompts live in `Prompts/`; registration is `AiModuleDiExtensions.AddAiModule()`.

**Prompts are embedded resources, not content files.** Consumers need no MSBuild plumbing and a
prompt can never go missing at runtime; the cost is that editing one requires a rebuild, which is
the right trade for a library. (The eval harness keeps its prompt as a copied content file, so it
can be iterated without recompiling — that difference is deliberate.)

### Registration

```csharp
builder.Services.AddAiModule(builder.Configuration.GetSection(AiModuleOptions.SectionName));
// or
builder.Services.AddAiModule(options => { options.ApiKey = ...; options.Model = ...; });
```

Options are validated with `ValidateDataAnnotations().ValidateOnStart()`, so a missing API key
fails at startup rather than on the first message.

Three registrations, all via `TryAdd` so a host can substitute any of them:

| Service | Lifetime | Notes |
|---|---|---|
| `IReleaseParser` | Singleton | The only type callers need |
| `RequestThrottle` | Singleton | One gate for the module — the rate limit is per **account** |
| `IChatClient` | **Keyed** singleton | Keyed on `AiModuleKeys.ChatClient` |

The `IChatClient` is keyed deliberately: registering this module must never replace an
`IChatClient` the host application registered for its own purposes.

### Telemetry

The module emits spans on the `MediaTracker.Ai` activity source (`AiTelemetry.ActivitySourceName`):
`parse release` per call, and `rate limit wait` for each wait on `RequestThrottle`. The wait is
most of a parse when posts arrive together — at 20 requests a minute, about 2.5 of 3 seconds — and
without its own span it reads in a trace as unexplained time before the HTTP call. A host that
traces adds the source to its tracer; the bot does.

## LLM client: Microsoft.Extensions.AI

**Decision: `IChatClient` from `Microsoft.Extensions.AI`, backed by `Microsoft.Extensions.AI.OpenAI` pointed at OpenRouter.**

Rejected alternatives:

| Option | Why not |
|---|---|
| Hand-rolled Refit interface | Full control, but hand-maintained DTOs for someone else's evolving API, no telemetry, no middleware, self-owned SSE parsing. Consistency with `ICoreApi` isn't a sufficient reason on its own. |
| Official `OpenAI` SDK directly | MEAI sits on top of it anyway; using it raw gives more verbosity and no abstraction benefit. |
| Semantic Kernel / LangChain.NET / LlmTornado | Far too much weight for structured extraction. SK additionally mishandles OpenRouter's HTTP-200-with-`error`-body responses. |
| OpenAPI codegen from OpenRouter's spec | Spec is polymorphism-heavy and loosely typed; generators need hand-editing to produce a compiling client. |
| OpenRouter-specific community NuGets | All pre-1.0 or near-zero adoption; single-maintainer risk. |

MEAI is GA, DI-native, gives `GetResponseAsync<T>` (schema generation + deserialization in one call), a `ChatClientBuilder` middleware pipeline, and OpenTelemetry. It is also the abstraction Microsoft's Agent Framework builds on, so the concepts transfer.

**Accepted trade-offs:**
- MEAI rides on the reflection-based OpenAI SDK. This breaks the solution-wide source-generation preference (Mapperly, Refit source gen, `JsonSerializerContext`). Accepted deliberately: the ecosystem alignment is worth more here than the consistency.
- OpenRouter-only body fields (`provider`, `models`, `reasoning`, `transforms`) are not modelled by MEAI.

  **Decision: inject them with `OpenRouterBodyPolicy`, a `PipelinePolicy` that rewrites the serialized request JSON**, rather than through `ChatCompletionOptions.Patch`.

  `Patch` is the documented escape hatch and reads better, but System.ClientModel marks `JsonPatch` `[Experimental("SCME0001")]` — it compiles only behind a suppression and is explicitly subject to removal. Since these three fields are load-bearing for OpenRouter and this is a library other projects depend on, taking a dependency on an evaluation-only API was not worth the ergonomics. The policy is stable API only, produces the identical wire format, and costs one JSON parse and re-serialize per request.

  This also sidesteps two SDK bugs that affected `Patch` on intermediate versions: patches being lost when options were cloned internally before the call, and state corruption when one `ChatCompletionOptions` instance was shared across concurrent calls.

  Rejected suppression strategies, for the record: `[Experimental("SCME0001")]` on our own members *relocates* the diagnostic to callers rather than silencing it, so it would climb from `BuildChatOptions` through `ParseAsync` to `IReleaseParser` and out onto the bot's call sites. Project-wide `<NoWarn>` would hide unrelated future uses. A narrow `#pragma` was viable — openai-dotnet does exactly that internally — but leaves the removal risk in place.
- MEAI has historically been inconsistent about emitting `strict: true` versus plain JSON mode depending on version. **Verify what actually goes on the wire** and rely on OpenRouter's `provider.require_parameters` as a backstop.

### Provider: OpenRouter

**OpenRouter reports some provider failures as HTTP 200 with an `error` body and no `choices`.** Every layer above treats that as success: the OpenAI SDK deserializes it into a `ChatCompletion` with an empty choice list, and MEAI's mapper then reads `Role`, which indexes `Choices[0]`. The observed symptom is `ArgumentOutOfRangeException(index)` thrown from inside the SDK — no status code to retry on, and a message that names nothing relevant.

`OpenRouterResponsePolicy` inspects the body at `PipelinePosition.PerTry` and throws `OpenRouterUpstreamException` for an `error` object or an empty `choices` array. These are **transient**: OpenRouter routes across a pool of providers, and the same request usually succeeds on the next one, so `LlmReleaseParser` retries them a small number of times with a short fixed delay — a reroute, not congestion. Retrying harder does not help when every provider for a model is unhealthy.



Base URL `https://openrouter.ai/api/v1`, `Bearer sk-or-v1-...`, `author/slug` model IDs. `HTTP-Referer` and `X-Title` headers set via a `System.ClientModel` `PipelinePolicy` at `PipelinePosition.PerCall`, so requests are attributable in the dashboard.

Key injected as `OPENROUTER_API_KEY`: Compose `.env` in dev, Kubernetes `Secret` in prod. Never in appsettings or the image.

## Structured output

**`response_format: { type: "json_schema", json_schema: { name, strict: true, schema } }`, plus `provider: { require_parameters: true }`.**

Critical distinction, since these are separate entries in OpenRouter's `supported_parameters`:

- **`response_format`** — the endpoint accepts the parameter, typically meaning `json_object` (JSON mode). Valid JSON, no schema enforcement.
- **`structured_outputs`** — the endpoint accepts `type: "json_schema"` and enforces the schema.

A model advertising only `response_format` will accept a `json_schema` request and return arbitrary JSON. Support is determined **per endpoint, not per model**: the same model served by two providers may support it on one and not the other, and endpoint support changes over time. Filter with `GET /api/v1/models?supported_parameters=structured_outputs` and check the Providers section of the model page.

**Measured finding: `require_parameters: true` is unusable with `:free` slugs.** It restricts routing to endpoints supporting *every* parameter in the request — `response_format`, `reasoning`, `temperature`, `max_tokens`. A free slug is pinned to one sponsored endpoint, so a single unsupported parameter leaves zero candidates and **every** call fails with `HTTP 404 — No endpoints found that can handle the requested parameters`. Observed on both candidate models.

Little is lost by leaving it off. OpenRouter already applies `response_format` (including structured outputs) as a *soft* routing preference by default: among a model's providers, only supporting ones receive the request. `require_parameters` adds one guarantee on top — that a request never reaches a model where *no* provider supports the schema — and the validator detects that case anyway, because a downgraded response produces garbage rather than a plausible pass.

Default is therefore `false`. Turn it on per-model when moving to a paid slug with several endpoints.

### Schema shape rules

Strict mode requires every property in `required` and `additionalProperties: false`. Consequences:
- Use **nullable** types, not optional ones (`string? Year`, never a missing property).
- Keep to JSON primitives — no `DateTime`, `Uri`, or `TimeSpan`. Parse after deserialization.
- `[Description]` attributes on properties carry the field-level rules into the schema.

## Model selection

**Selected: `nvidia/nemotron-3.5-super-vl:free`, falling back to `nvidia/nemotron-3-ultra-550b-a55b:free`.**

Measured 2026-10-27 against the other fresh free Nemotrons, the bot's own request, the four captured
posts three times each:

| | Ultra 550B | Super VL | Lightning |
|---|---|---|---|
| `structured_outputs` | no | yes | no |
| mean / median / max | 4.4 / 1.6 / 31.2 s | 0.9 / 0.9 / 1.1 s | 3.1 / 1.3 / 21.4 s |
| usable parses | 12/12 | 12/12 | 6/12 |
| uptime, last day | 100 % | 79 % | 100 % |

Ultra and Super VL answered identically. Ultra returned clean JSON every time without an enforced
schema, so it is the fallback for Super VL's uptime. Lightning transliterates Ukrainian names into
Latin ("Клеватесс: legenda pro volodaria…") and is out. OpenRouter's latency and throughput figures
rank Super VL last, but a parse is ~50 output tokens, where time to first token is all that counts.
The free limits — 20 requests a minute, 1000 a day with credits bought — are per account, not per
model.

Why the model changed: on 2026-10-27 the free endpoint of `nvidia/nemotron-3-super-120b-a12b:free`, its only one, began answering
every call `404 Provider returned error`, and each forward failed. Its successor matched the old model's
parse on the four captured posts (it dropped "II" from "Clevatess II", as the schema asks), in about 2 s
each. `dots-studio/dots-3-note-preview:free`, the first fallback, matched too but misspelled one Ukrainian word. OpenRouter's `models` fallback does take over
from a dead primary. `xingchen-agi/xing4.0-29b-a4b:free` was rate-limited upstream after one call.

### Season rules measured on 40 captured posts (2026-10-27)

A bare number right after the title (`Дівчина напрокат 5`) is the season, unless it belongs to the
title (`Тацукі Фуджімото 17-26`). Without the rule Super VL read `…підземеллям 3` as season 1 every
time. Asking the model to *act* on a part (report season 1, write the part into the name) made
Super VL invent parts — `Монолог травниці (Сезон 3)` came back season 1 with `, сезон 3, частина 1`
appended. A prompt rule stating only what a part is not gave 48 of 48 seasons right on both models,
but was taken out: without it `Чітосе… Частина 2` is season 2 (3 of 3 runs), which led matching to the
right external id through the prequel walk, and with it `…підземеллям 2` lost its tag in 2 of 3 runs.
The schema's season description still says a part is not a season. Parts are handled in code: the validator reads a part of 2 or more from the body as `ParsedRelease.Part` —
`частина 2`, `2-а частина`, `Part II`, `2nd cour`, `cour 2`, and `друга частина` where it ends a
phrase, as `друга частина історії` names an episode, and the bot never joins a part to an existing title
unasked, since an earlier part or season shares its names and printed season.

**Previously: `nvidia/nemotron-3-super-120b-a12b:free`.** Across four eval runs it never produced an unparseable response, and its true latency (measured after the throttle gate) is roughly 1s against Gemma's 15–19s.

`google/gemma-4-26b-a4b-it:free` scored comparably on field accuracy but returned an unparseable response in two of three runs, on a different case each time — which points at intermittent schema non-enforcement on that free endpoint rather than a hard case it can't handle. Not viable for an interactive bot at ~18s either way.

Candidates evaluated:
- `nvidia/nemotron-3-super-120b-a12b:free` — 120B/12B-active hybrid MoE, structured outputs + JSON schema validation, large context.
- `google/gemma-4-26b-a4b-it:free` — the MoE variant. **Note: the free `gemma-4-31b-it` endpoint does not advertise `structured_outputs`; only the 26b does.** The paid 31b listing does support it.

Both have configurable thinking modes. Disable reasoning via `reasoning: { enabled: false }` in the JsonPatch. Even disabled, Gemma 4 models at 31B and above are documented to still emit thinking tags in some configurations, so keep a defensive "strip everything before the first `{`" step regardless.

Free-tier constraints: rate limits are per-day *and* per-minute, free slugs churn without notice, and availability is less stable than paid routes. Fine for a personal bot; keep the model slug in configuration and a `models` fallback array so a 429 or a delisting doesn't take the feature down.

**Rate limiting is a module concern, not a call-site concern.** The `free-models-per-min` budget is per **account**, not per model, so `RequestThrottle` is registered once for the module and spaces all request starts. On a 429 the parser honours `Retry-After` when present, backs off exponentially otherwise, and pushes the shared gate back so concurrent callers slow together rather than each rediscovering the limit. Only 429 is retried — a wrong or unparseable answer is never retried.

## Operation 1: Release parsing

### Output shape

**Two records, not one: a wire shape and a domain shape.**

```csharp
// internal — the model's structured-output target
internal sealed record ReleaseParseResponse
{
    public required IReadOnlyList<string> Names { get; init; }
    public required int Season { get; init; }
    public required string? Year { get; init; }   // string: stops a model inventing 0
    public required IReadOnlyList<string> Tags { get; init; }
}

// public — what callers receive
public sealed record ParsedRelease
{
    public required IReadOnlyList<string> Names { get; init; }   // priority-ordered
    public required int Season { get; init; }
    public required int? Year { get; init; }      // int: the domain has no use for a string
    public required IReadOnlyList<string> Tags { get; init; }

    public string PrimaryName => Names.Count > 0 ? Names[0] : string.Empty;
}
```

They were one record initially, and the schema's constraints leaked into the domain. Strict JSON-schema mode dictates JSON-primitive types and every property `required`; the domain has no reason to inherit that. `Year` is the visible case — a nullable string on the wire because a model handed an `int?` will invent `0` for an absent year, and an `int?` in the domain because that is what a year is. `ParsedReleaseValidator` is already the boundary between raw model output and validated result, so the conversion and range check happen there.

**A single ordered `names` list, not `name` + `alternative_names`.** The split was tried first and abandoned: with two fields the model has to sort *and then* assign slots, and a mistake anywhere in that chain corrupts both fields at once. With one list, sorting is the whole job — a mistake degrades one position instead. Callers use `PrimaryName`.

**Season never appears in a name.** Display names are composed downstream (Core's `TitleDto.DisplayName`: `"Пихкиця, s2 2026"`). An earlier rule embedded `, N сезон` in the primary name and immediately raised the question of whether alternatives should carry it too; keeping the season in exactly one field removed the ambiguity.

The rest of the field-level rationale is unchanged: a single ordered `names` list, and season reported only in `Season`.

### Extraction rules

1. **Name location** — often the first line, not reliably. May have to be derived from a tag. Release-filename lines (`[ Team ] Title - 01 [Author]`) put the title between the bracket groups.
2. **Language priority** — `ukr > rus > en > jp`, applied to the ordering of `Names`. Holds regardless of whether a name came from the body or a tag.
3. **Most complete form wins** — tags are frequently abbreviations. A name contained within another is the same name; only the longer survives. This precedes language priority: a short tag form never outranks a longer form of the same name.
4. **Tag-derived names** — strip `#`, replace `_` with spaces, split Pascal/camel case, then strip release markers (`MVO`/`DUB`/`SUB`/`даб`/`саб`) and any trailing season digit. Copy the tag's letters exactly; never re-spell into another language's orthography. The validator enforces the stripping: the body holds the tag verbatim, so a name spelling out a whole tag would otherwise pass as grounded with its marker on, as `Neko to Ryuu MVO` did.
5. **Season** — default `1`. `S2`, `2 сезон`, trailing `_2` on a tag all mean `2`. Episode counts (`серія 1 з 12`, `24/24`) never set it.
6. **Capitalization** — sentence case, proper nouns preserved.
7. **Trailing punctuation stripped**; internal punctuation kept (`Тасуукецу. Доля більшості`).
8. **Tags** — verbatim with the leading `#`, never mutated.
9. **Tag filtering** — discard channel/team tags and generic type tags (`#Озвучення`). Where two differ only by DUB/MVO vs SUB, discard SUB. Where `#tag` and `#tag@channel` both appear, keep the bare form.
10. Empty lists are `[]`, never `[""]`.

### Pipeline

Deterministic work is done in C#, not by the model:

```
raw text
  → TagExtractor            regex, as Telegram reads tags (not in links, not mid-word); @channel variants collapsed, SUB duplicates dropped
  → RequestThrottle         shared per-minute gate
  → LLM                     text + candidate tag list in, ParsedRelease out
  → ParsedReleaseValidator  tidy → ground/snap → drop the channel → collapse → sort → recover tags
```

The validator, in order:

1. **Tidy** — strip trailing punctuation and season markers.
2. **Ground or snap** — a name must normalize-match the body or a kept tag. A near miss (within a small edit distance) is **snapped to the source spelling** rather than dropped. This repairs the observed failure where a model re-spells a Ukrainian name in Russian orthography while reading it off a tag (`Заснежена` → `Засніжена`). Tags are tried first: their spelling is authoritative and the candidate set is tiny. The body pass uses a tighter tolerance and a minimum length, since the body offers thousands of candidate spans rather than a handful.
3. **Drop the channel** — a name or kept tag that spells out the channel's name (case, spaces and punctuation aside) is the team's: a post can call itself «В лапках» in the body and tag `#Влапках`, and the model took both for the title. Kept when it is the only name, since a channel may be named after the one show it releases.
4. **Collapse short forms** — a name contained in another is dropped; the longest wins.
5. **Sort by language priority** — as far as script allows. Cyrillic before Latin covers the ukr/rus > en/jp boundary outright; `їієґ` vs `ыэъё` separates Ukrainian from Russian. English and Japanese romaji are indistinguishable by script, so those keep the model's relative order (stable sort). Verified consistent with all 16 labelled cases.
6. **Recover tags** — a candidate tag whose text is contained in a surviving name is re-added if the model dropped it. Precision-safe: a channel tag or a generic `#Озвучення` is never a substring of the title. This depends on the `@channel` collapse having run first.
7. **Sanity-check** season and year.

Rationale for the split:

- **Tags are a regex problem.** `#\S+` is free and cannot hallucinate. The model's only job is *selecting* which candidates belong to the title. Constraining it to a supplied list makes "preserved without mutations" a hard guarantee.
- **Repair beats rejection.** The first version of the validator dropped anything ungrounded, which turned a one-character transcription slip into a lost name and a wrong primary. Snapping recovers the name and the ordering.
- **Ordering is mechanically decidable** at the script boundary, so it shouldn't be left to the model.

**Every repair is logged at `Debug`.** This matters: steps 2, 3 and 5 mean the module now corrects three things the model can get wrong, so output quality overstates model quality. The volume of repair logs is the real signal that a prompt or model needs attention.

## Evaluation

`MediaTracker.Ai.Eval` runs labelled posts through the real `IReleaseParser` — prompt, schema,
policies and validator — against one or more models, and scores them field by field; see its
README. The first version, 16 hand-labelled cases, was lost; the current one (2026-10-27) holds 40
real forwards. Its first run, Super VL with the season rules: 38 of 40 right, every season and part
right, 3 repairs, median 0.9 s. Runs used up the free day's 1000 requests, so the set was cut to 14:
every case with a note, and two plain posts. Case ids are kept, so older notes still find them.

The model's own judgement does not flag doubtful posts (2026-10-28, Super VL). A `doubt` sentence
was raised only where the prompt named the pattern (`Частина 2`), so it was a rule in disguise. A
0–100 `confidence` came back 95 or 100: never 100 on a wrong or part post, but 95 on most right
ones too. A `clarity` rating of the post spread wider, 60–100, and was lowest on thin posts
(`01 Нія Лістон - DUB`, a lone `#…ірумо4`), yet scored part posts like plain ones; narrowed to the
season it fell back to 90–100. Doubtful posts are caught in code instead.

Two scoring lessons worth keeping:

- **Errored cases must score as fully failed**, not as zero fields out of zero. The first report silently flattered the model that failed hardest, because its unparseable responses shrank its own denominator.
- **Latency must be measured after the throttle gate.** Folding the module's own queueing into the number made a 0.9s model look like 4.9s — exactly the throttle interval.

Declared parameter support does not predict quality on this task; the eval set decides. Canary cases of the lost set, worth labelling again when such posts turn up: **#4** (input is a single hashtag, requires word-splitting into a title), **#8** (Ukrainian name available only from a tag, commonly mistranscribed as Russian), **#16** (PascalCase splitting in two scripts plus discarding a generic tag).

## Open items

In **`todo.md`**.
