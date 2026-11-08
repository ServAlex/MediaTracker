# Project Overview

## Purpose
A project to track series the user is interested in and the sources of those series.

## Companion Documents

This file is the map. Detailed decisions live alongside it:

| Document | Covers |
|---|---|
| `ai-decisions.md` | The `MediaTracker.Ai` module — LLM client choice, structured output, model selection, release-parsing rules and the deterministic pre/post-processing pipeline |
| `working-rules.md` | How multi-step work is planned — steps, acceptance criteria, ordering, and keeping the solution runnable at every step |
| `practices.md` | How the work is done — commit discipline, the snapshot workflow, what adding a command or button takes, the constraints Telegram imposes and the measurements behind several decisions |
| `duplicate-detection.md` | External-ID resolution (AniList + arm-server), the three season fields, duplicate scoring and tiers, merge semantics, post-text retention, review in Telegram, notifications and background jobs |
| `todo.md` | Everything open — to do, to evaluate, to check — in one list |
| `assistant-memory.md` | A copy of what the coding assistant remembers about working on this project |

## Components

### 1. Backend — `Core`
- Built with .NET 10.
- Source of data for both the frontend and the Telegram bot.
- Has its own PostgreSQL database: `core-db`, accessed via EF Core `DbContext` named `CoreContext`.
- Has its own EF Core migrations, applied on container start. When they still fail after three attempts Core exits rather than serve an old schema, which its health check would not notice.
- API organized as vertical slices per feature (e.g. `Titles`, `TitleSources`), each with its own DTOs, mapper, and endpoints — one FastEndpoints class per endpoint.

### 2. Frontend
- Built with React 18.3.
- Consumes data from the backend (`Core`).

### 3. Telegram Bot
- Built with .NET 10.
- Uses the [Telegram.Bot](https://github.com/TelegramBots/Telegram.Bot) library for Telegram Bot API integration.
- Consumes data from the backend (`Core`) via a Refit-generated client, using the shared `MediaTrackerContracts` project.
- Has its own PostgreSQL database: `bot-db`, accessed via EF Core `DbContext` named `BotContext`.
- Has its own EF Core migrations, applied on container start.
- Arranged by feature. `Messaging/` is how updates arrive and replies go out: `Updates/` (the polling
  worker, routing, lanes, telemetry, the whitelist), `Commands/` and `Callbacks/` (dispatchers, the
  handler bases, prompts, `/help` and `/start`) and `Buttons/` (button data, its codec and cache, and
  `Keyboards`, which only turns rows of buttons into a keyboard). `Features/` holds one folder per
  feature — `Titles/` (`Details/`, `Lists/`, `Status/`, `Rename/`, `Tags/`, `Extras/`), `Sources/`,
  `ExternalIds/` (with `Add/`), `Duplicates/` (with `Verdicts/` and `Absorb/`), `Releases/`, `ChatRoles/`,
  `Inline/`, `Queue/`, `DevTools/` — each with its handlers, its button data (`Buttons.cs`) and the
  menus only it builds; one used by several (title details, their menu and buttons) sits in the
  feature that owns it. Each registers its own services; `AddBot` composes them.

### 4. Shared Contracts — `MediaTrackerContracts`
- Class library referenced by both `Core` and the Telegram Bot.
- Contains the API DTOs and the enums they carry, one folder per area (`Titles`, `TitleSources`, `Duplicates`, `Notifications`) — the single source of truth for both sides of the API contract, avoiding duplicated/drifting shapes.
- Contains `ICoreApi`, a Refit interface describing every `Core` endpoint; consumed by the bot via `AddRefitGeneratedClient<ICoreApi>()` (Refit's source-generator-based client, no reflection at runtime).
- References the `Refit` package (needed for the Refit attributes on `ICoreApi`); mapping code (Mapperly mappers) stays in `Core`, not here — this project only describes shapes, not behavior.

### 5. AI Module — `MediaTracker.Ai`
- Class library referenced by whichever project needs AI-backed operations (the Telegram bot today; possibly `Core` later). Not a separate service — an in-process library avoids a second container, a network hop, and a duplicated set of secrets, while keeping a clean seam.
- Registered with `builder.Services.AddAiModule(...)`, binding `AiModuleOptions` from the `Ai` configuration section or configured inline. Options are validated at startup.
- Exposes **domain operations**, not LLM primitives. Currently one: `IReleaseParser`, which turns a raw Telegram channel post into a `ParsedRelease` (`Names` priority-ordered, `Season`, `Year`, `Tags`). Prompts, JSON schema, model slug, rate limiting and post-validation are all internal.
- Built on `Microsoft.Extensions.AI` (`IChatClient`) over the official OpenAI SDK pointed at OpenRouter's OpenAI-compatible endpoint. The `IChatClient` is registered **keyed**, so the module never replaces one the host app owns.
- Detailed decisions, extraction rules and the deterministic pre/post-processing pipeline live in **`ai-decisions.md`**.
- Model choice is validated by `MediaTracker.Ai.Eval`, a standalone console project outside the solution that scores candidate models against labelled cases.

## Persistence
- Database engine: PostgreSQL.
- `core-db` — used by the backend (`Core`).
- `bot-db` — used by the Telegram bot.
- Each database is independent, with its own EF Core migrations, applied on container start.

## Infrastructure & Deployment
- Entire project is dockerised.
- During development: components are brought together via Docker Compose.
- Production: k3s with Flux, from the manifests in `deploy/` (kustomize); `deployment.md` has the whole of it, with release and setup steps. `./build_and_push.sh [tag]` builds and pushes both images with the release's date tag, today by default; the tag is then set once, in `images:` of `deploy/kustomization.yaml`, which maps the deployments' placeholder images `core-image` and `bot-image` to the registry's. The namespace `media-tracker` and the secret `media-tracker` (the bot token and the OpenRouter key, SOPS-encrypted) belong to the cluster-configs repo, which also points Flux at `deploy/`.
- Kubernetes probes: Core is ready on `/health` and alive on `/alive`, which checks no dependency, so a database outage does not restart it. The bot runs as one replica with `Recreate` — Telegram allows a single long-polling consumer — and has only a liveness probe: it touches `/tmp/alive` at start and on each successful `getUpdates` (a long poll of up to 100 s), and the probe fails once the file is 5 minutes old. Polling errors are only logged, so a revoked token or a lost connection would otherwise leave it running and idle. An HTTP endpoint is only worth adding if the bot moves to webhooks.
- Inter-service calls (e.g. bot → `Core`) use the Compose service name as host (e.g. `http://core:8080`), not `localhost` — `localhost` inside a container refers to that container itself, not sibling services.
- Healthchecks: `core-db` and `bot-db` (`pg_isready`), `arm-server` (an id lookup) and Core (`curl` on `/health`, which checks its database too — `curl` is installed in Core's image for this). Core waits for its database and arm-server to be healthy, the bot for its database and Core. The bot has no healthcheck: it serves no HTTP.
- `./start_bot.sh` rebuilds and starts Core and the bot with `docker compose up --wait`, then waits for the bot's `Application started` line, read from the container's own start time; `./run_tests.sh` runs both test suites.

## Telemetry

Core and the bot send traces, metrics and logs over OTLP to the **Aspire Dashboard**, a
development-only container in Compose (UI on http://localhost:18888; it keeps everything in
memory). Each request, background job or bot update is one trace, with the SQL and outgoing HTTP it
caused as its steps, and a bot update's calls to Core continue the same trace — so a slow page
press shows which step was slow. Nothing is sent unless `OTEL_EXPORTER_OTLP_ENDPOINT` is set (Compose
sets it), so tests and a bare `dotnet run` export nothing.

A bot update's span is named for what it was, coarsely enough to group by and never with text a
user typed: `callback tlp` (a button, by its `ReplyData` tag), `command /search`, `forward`,
`reply`. An update taking longer than a second also logs `Slow update: <name> took <ms> ms`, which
needs no dashboard to be seen. A queued forward's span carries `update.queued_ms`, how long it
waited for its turn, and the AI module adds `parse release` and `rate limit wait` spans inside it.

An outgoing SQL or HTTP call that would start a trace on its own is dropped (`NoLoneClientCalls`):
alone it is idle polling — the job processor's checks for due work, the bot's long polls to
Telegram. `/health` is not traced either. The same data can later go to the cluster's Prometheus and
Grafana by pointing the endpoint elsewhere; nothing in the code is tied to the dashboard.

The dashboard's data can also be read over HTTP: `GET /api/telemetry/traces` and
`/api/telemetry/resources` on port 18888.

## Data Model

### Entity: `Title`
```csharp
public class Title
{
	public Guid Id { get; set; }
	public required string Name { get; set; }              // no season or year; seeded at creation, editable
	public List<string> AlternativeNames { get; set; } = []; // hand-entered + merged-away titles' names; never machine-written
	public List<string> ExternalNames { get; set; } = [];    // current AniList match's names; replaced or cleared with it
	[NotMapped] public List<string> AggregatedNames => ...;  // AlternativeNames ∪ ExternalNames ∪ every source's Names
	public TitleStatus Status { get; set; }
	public List<string> Tags { get; set; } = [];      // USER-CURATED, never derived from sources
	public List<string> ExternalLinks { get; set; } = [];
	public List<TitleSource> Sources { get; set; } = [];
	public ExternalIds ExternalIds { get; set; } = new();
	public List<ExternalIdCandidate> ResolutionCandidates { get; set; } = [];
	public AiringSeason? AiringSeason { get; set; }
	public int? AiringYear { get; set; }
	public int? SequelDepth { get; set; }
	public DateTime? AiringStartDate { get; set; }
	public DateTime CreatedAt { get; set; }
}
```

- `Name` stores no season or year. `TitleDto.DisplayName` adds them on every read: `"Пихкиця, s2 2026"`.
- `AlternativeNames` holds names people gave, including those of titles merged into this one; machine writers never touch it. `ExternalNames` holds the matched AniList entry's names and is replaced or cleared along with the match, together with `AiringSeason`, `AiringYear`, `AiringStartDate` and `SequelDepth`.
- `AggregatedNames` is **not stored**: the union of `AlternativeNames`, `ExternalNames` and every `TitleSource.Names`, computed by a `[NotMapped]` property on `Title`. It is both the display list and the matching corpus, and it is what makes a merge mostly just relinking sources.

### Entity: `TitleSource`
```csharp
public class TitleSource
{
	public Guid Id { get; set; }
	public Title? Title { get; set; }
	public Guid TitleId { get; set; }
	public bool IsPrimary { get; set; }
	public List<string> Names { get; set; } = [];     // priority-ordered, never carries a season
	public int ParsedSeason { get; set; } = 1;        // 1 means UNSPECIFIED
	public int? Year { get; set; }
	public required string Link { get; set; }         // t.me/<username>/<id>, or t.me/c/<chat id>/<id>
	public string? PostText { get; set; }             // the forwarded post's text, as parsed; none for a bare media post
	public required string ReleaserName { get; set; } // the chat's title
	public required string ChannelId { get; set; }    // the chat's username, else its numeric id
	public DateTime RegisteredDate { get; set; }
	public required DateTime OriginalDate { get; set; }
	public List<string> Links { get; set; } = [];
	public List<string> Tags { get; set; } = [];      // as published by the release team
}
```

- Every source is a forwarded post, so it always has a link, releaser, channel and date. A chat without a public username is linked as `t.me/c/<chat id less -100>/<message id>`, which opens only for its members, and identified by its numeric id.
- `TitleId` is the explicit FK used for querying/filtering without loading `Title`.
- `Title` is a nullable navigation property (not `required`) — the relationship is driven by `TitleId`; `Title` is populated only when explicitly `Include`d.
- Exactly one `TitleSource` per `Title` may have `IsPrimary = true`, enforced by:
  - a partial unique index in Postgres: `UNIQUE (TitleId) WHERE IsPrimary = true`
  - application logic: a title's first source is always created as primary; subsequent primary changes go through a dedicated promote action, which demotes the previous primary in the same operation.

### Enum: `TitleStatus`
```csharp
public enum TitleStatus
{
	NotDecided,
	ToWatch,
	Watching,
	CatchingUp,
	Completed,
	Paused,
	Dropped,
	Skip
}
```

## Duplicate Detection & External IDs

Titles arriving from different release teams may share no characters (`Пихкиця` and `Кішка-куряга` are two Ukrainian translations of one series), so detection rests on external IDs and structured evidence rather than string similarity. Every merge is proposed and manually approved.

- **AniList GraphQL** resolves names to IDs; **arm-server** (Fribb's anime-lists, self-hosted via Docker) supplies MAL and AniDB IDs by local join. AniDB's own API is never called — its rate limits make it unusable as a resolver.
- Resolution is **provisional** until approved. Many titles may hold one id provisionally — strong evidence, still reviewed — but only one may hold it approved.
- Three separate season fields: `AiringSeason`/`AiringYear` (display), `SequelDepth` (matching), `TitleSource.ParsedSeason` (matching, and the `s2` in the display name). `ParsedSeason == 1` means *unspecified* and is scored as near-neutral.
- Detection produces a **score plus an evidence list**, banded into tiers, and every proposed merge is reviewed. The one automatic merge is approving an AniList id another title already has approved: an id can be held provisionally by many titles but approved by one.
- Original post text is retained as `TitleSource.PostText`, so a bad merge is recoverable by reprocessing rather than by re-forwarding messages by hand.
- Review happens in the bot: `/duplicates [text]` steps through pending pairs, one message at a time, with merge either way and "not a duplicate"; title details links to that title's pairs and verdicts.

Full rationale, scoring weights and the review flow: **`duplicate-detection.md`**.

## Telegram update handling

`TelegramWorkerUpdateHandler` only routes. An update is a forwarded release, a message, a button
press, something deliberately ignored, or unknown — and unknown still throws.

| Kind | Goes to |
|---|---|
| Forwarded post | `Features/Releases/ForwardedReleaseHandler`, which registers the release in every chat: it looks for the same release (see `duplicate-detection.md`, *Ingest-time check*) and adds a source to it, or creates a title. When that channel is already a source, a later post moves the source's link and date to it — the post forwarded last is where watching resumes — and the same post changes nothing. Several matches ask which title it is for, with a button per title and one for a new title (`RegisterReleaseData`, carried through the callback cache). A chat whose `ChatRole` is a status then sets that status, lowering one too; a `Default` chat leaves it and shows what the model parsed. A post the model found no names in is still registered, named after its first hashtag or else its link, so it can be found and given its external id by hand. Handled from a queue of its own, below |
| Message | `Messaging/Commands/MessageDispatcher` → the first `IMessageHandler` whose `Matches` holds |
| Button press | `Messaging/Callbacks/CallbackDispatcher` → the `ICallbackHandler` registered for the decoded `ReplyData` type |
| Inline query (`@bot text`) | `Features/Inline/InlineQueryHandler`: the text as typed first, then matching titles and tags; `#text` suggests tags only; `%text` titles only, each posting its id as well (`PickedTitle`) — `%`, not `!`, which phone keyboards detach from the bot's name. Inline mode must be on in BotFather |

**Forwards do not hold up anything else.** `TelegramWorker` passes each update through
`UpdateLanes`: a forwarded release goes to a queue handled one at a time, everything else is
handled as it arrives. A forward waits seconds on the AI rate limit — 3 s apart at 20 requests a
minute — so handled inline, twenty forwarded together held every button press behind them for a
minute. One at a time because two forwards of one show handled together would both create a title;
their order does not matter. Stopping drops what is still queued — Telegram will not resend it — and
logs how many were left to forward again. `ForwardQueue`, a singleton holding the queue, counts what
waits, what runs and what was handled since start; `/queue` shows it beside Core's `GET /status`.
`/dropAll` empties the queue before resetting Core; the forward already running finishes, so it may
leave one title behind.

What adding a command or a button takes, prompts and redrawing (**Adding to the bot**), and the
invariants the structure depends on (**Two invariants that the tests cannot defend**) are in
`practices.md`.

**A pick from the bot's suggestions is only text.** The query carries no chat or replied-to
message, so suggestions cannot know what they are for. A client with inline mode on will not send
`@bot text` at all — Enter starts a new line — only a picked result; hence the text as typed is
always the first suggestion, captioned only "As typed" since it may be a search or a new tag. A
pick answering a prompt is the prompt's (add tag, find a duplicate); any other is searched for by
`ViaBotSearchHandler`, after the prompts. The `🔍 Search` button under `/list`, and `/search`
alone, put `@bot ` in the input.

## Testing

`MediaTrackerTelegramBot.Tests` pins the behaviour of the Telegram update handling. The tests are
**characterization tests**: they record what the handler did before it was split up,
quirks included, rather than asserting what it should do. Only the public entry point
`HandleUpdateAsync` is exercised — everything below it is what the refactor moved, so testing it
directly would protect nothing.

Fixtures are recorded from the running bot rather than written by hand.
`MediaTrackerTelegramBot/Infrastructure/Capture/` wraps the Core client, `IReleaseParser` and the
outbound bot client, and writes one JSON file per handled update containing the `Update`, the Core
exchanges, the model's answer, the outbound Telegram calls and the bot DB either side. It registers
nothing unless `Capture:Enabled`; `CAPTURE=true docker compose up telegram_bot` turns it on and the
files land in `./captures`. `tools/scrub_captures.py` remaps real ids before fixtures are committed.

On replay, Core is faked *below* Refit via `ConfigurePrimaryHttpMessageHandler`, so the real
`ICoreApi` and the DTO contract stay under test; the bot DB is a real Postgres container running the
real migrations, and services come from the bot's own `AddBot`, so a new one cannot
be missing from the tests. The snapshot holds the outbound calls, the Core call sequence, the resulting DB rows
and any exception. Values that cannot repeat — the `CallbackDataCache` Guid and expiry the handler
writes when a payload overflows Telegram's 64-byte `callback_data` limit — are replaced with
placeholders; everything else is compared verbatim.

Two things the suite depends on: the tests pin `InvariantCulture`, so a reply that formats a date or a
number reads the same on every machine, and Core's plain-text endpoints (`/dev/db-info`,
`/dev/migrations`) are recorded as JSON strings and unwrapped on replay.

`MediaTrackerCore.Tests` covers Core. It hosts the real app in-process with `WebApplicationFactory`
against its own Postgres container, so startup migrations, partial indexes and transactions are the
real ones; tests call the HTTP endpoints and read the database through a fresh `CoreContext`. The
background job processor is switched off there (`BackgroundJobs:Enabled=false`), so a test sees
exactly what was enqueued and nothing reaches AniList. `Data/` holds titles exported from a real
database by `tools/export_core_titles.py`, the raw material for labelled matching cases.

Fixtures named `synthesized-*` are hand-built from recorded ones: states the bot cannot easily be
driven into (an expired button, the parser returning nothing), and features added since the last
capture session, whose Core answers are written rather than recorded.

Five forwards from 2026-10-27, one per path — a new title, a season, a year, joining a title, the
same channel's next post — are fixtures. The posts that check a parsing rule are cases in
`MediaTracker.Ai.Eval`, which scores the parser against a model rather than pinning the handler.

## Open Items

Open work — to do, to evaluate, to check — is in **`todo.md`**.

## API

Built with [FastEndpoints](https://fast-endpoints.com) (REPR: one class per endpoint, found by assembly
scanning). Each endpoint file holds its request DTO and the endpoint: routes and the feature's `Group`
(prefix and OpenAPI tag) in `Configure()`, dependencies through the primary constructor, and a handler
returning typed results (`Results<Ok<T>, NotFound>`), so responses are written exactly as before. A
request DTO binds route values to its properties and the contract DTO from the body with `[FromBody]`;
a required query value is `[QueryParam(IsRequired = true)]` — C#'s `required` does not make FastEndpoints
reject a missing one. Request bodies are read with the `ConfigureHttpJsonOptions` settings. Binding and
validation failures answer 400 as problem details. Every endpoint allows anonymous access through the
global configurator, since FastEndpoints otherwise requires authentication. `CoreApiRouteTests` checks
that every `ICoreApi` call has an endpoint. DTOs are C# records, separate from EF entities. Mapping
between entities and DTOs via Mapperly. OpenAPI via `FastEndpoints.OpenApi` (over
`Microsoft.AspNetCore.OpenApi`), served at `/openapi/v1.json` in Development only. No UI is installed yet (Scalar was intended, but the package was never added). No authentication yet.

### `Titles`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/titles?query=&status=` | list titles; both params optional. `query` matches (case-insensitive, substring, taken literally: `%`, `_` and `\` are not wildcards) against title name, alternative names, any source's names, title tags, or any source's tags. `status` filters by exact `TitleStatus`. Combined filters are AND'd. |
| `GET` | `/titles/{id}` | get one title; its `ExternalIds.Lookup` is the latest external-id resolution job unless it succeeded (queued, running or failed, with the error), which lists do not carry |
| `GET` | `/titles/same-release?names=&names=&season=` | titles a forwarded release already belongs to: a name equal after normalization, and the same highest source season. The bot's ingest-time check |
| `POST` | `/titles` | create a title, optionally with its first sources nested. The first source is primary. There is no whole-title update: each change below is its own endpoint (see `practices.md`, *Null means the value does not exist*). Enqueues external-ID resolution after commit — nesting exists so the job cannot read a title that has no sources yet |
| `DELETE` | `/titles/{id}` | delete a title |
| `POST` | `/titles/{id}/status` | set a title's status only, via `SetTitleStatusDto { Status }`; dedicated action endpoint for a frequent single-field change, same pattern as `TitleSources` promote |
| `POST` | `/titles/{id}/name` | rename only, via `RenameTitleDto { Name }`; a changed name queues what matching needs |
| `POST` | `/titles/{id}/tags` | add a curated tag, via `TitleTagDto { Tag }`, appended in SQL so concurrent edits all land; a tag the title has in any case is not added again |
| `DELETE` | `/titles/{id}/tags?tag=` | remove a curated tag, in SQL; 204 also when the title did not have it |
| `POST` | `/titles/{id}/retry-external-id-resolution` | queue external-ID resolution again, e.g. for a title stuck at `NoMatch`. 202; 409 when the id is already approved; 404 for an unknown title |
| `POST` | `/titles/from-external-id` | add a title from `AddTitleFromExternalIdDto { Source, Id, AddedBy }` (AniList, MyAnimeList or AniDb id): returns `AddedTitleDto { TitleId, AlreadyTracked }` — the existing title when one has the entry approved, else a new approved one named after the entry. 400 when no AniList entry is found |
| `GET` | `/titles/{id}/external-id-candidates` | the five best AniList entries the last resolution considered, best first: `ExternalIdCandidateDto { AniListId, Name, Year, Score }`. "Set External ID" offers them as buttons reading `#. year. score. name`, with their AniList links numbered alike in the message (Telegram centers button text; it cannot be aligned). 404 for an unknown title |
| `POST` | `/titles/{id}/external-id` | set the AniList entry by hand, via `SetExternalIdDto { Source, Id, SetBy }` (AniList, MyAnimeList or AniDb id, the latter two mapped through arm-server): applied as resolution applies its own winner (cross-mapped ids, airing season, depth, names), then approved — so an id another title already has approved merges the two. Returns `ApproveExternalIdsResultDto`. 409 when the id is already approved, 400 when no AniList entry is found |
| `POST` | `/titles/{id}/approve-external-id-resolution` | confirm the resolver's provisional match, via `ApproveExternalIdsDto { ApprovedBy }`. Returns `ApproveExternalIdsResultDto { TitleId, MergedInto }`; `MergedInto` names the surviving title when the approval merged this one away (see `duplicate-detection.md`, *Resolution state*). Idempotent when already approved; conflicts when there is no provisional match to confirm. A real approval enqueues `DetectDuplicates` for the title unless `ExternalIds:DetectDuplicatesOnApproval` is off |
| `POST` | `/titles/{id}/merge-into/{targetId}` | merge title `id` into `targetId`, via `MergeTitlesDto { MergedBy }`: sources move, names/tags/links are kept, a `TitleMergeRecord` is written, `id` is deleted, and `DetectDuplicates` is queued for the winner. Returns the winner. 400 when the ids are equal, 404 when either is missing |
| `GET` | `/titles/{id}/merges` | the titles merged into `id` that can be taken back out, newest first, as `MergeRecordDto { Id, LoserTitleId, LoserName, SourceCount, MergedAt, MergedBy }` |
| `POST` | `/merges/{id}/undo` | take a merged title back out, via `UndoMergeDto { UndoneBy }`: recreated under its old id with its own fields and sources, and the winner gives back what it took. Returns the restored `TitleDto`; 404 for no record, 409 when it is undone already or cannot be |
| `GET` | `/titles/tags?query=` | tags containing `query`: curated first, then the sources', distinct ignoring case. The bot's inline suggestions |
| `GET` | `/titles/status-counts` | returns `TitleStatusCountDto { Status, Count }` for every `TitleStatus` value (zero-filled for statuses with no titles) |

`TitleDto` also includes read-only `MainSourceName` and `MainSourceLink` (both nullable), populated from the title's primary `TitleSource` and not present on the entity — set manually in the endpoint after mapping, ignored by Mapperly. `DisplayName` is the name with season and year, the year marked "2026?" while it comes from an unapproved AniList id. `AggregatedNames` comes from the entity's computed property, so the endpoints `Include` every source, not just the primary.

`TitleDto.ExternalIds` carries the resolved AniList/MAL/AniDB ids and their `ResolutionState`. Ids, not URLs: the link shape is a display concern, and the bot composes it in `ExternalIdLinks`. It is always there; the ids are null until a match is applied, and `State` says why.

### `TitleSources`

Sources are listed/created under their parent title, but read/updated/deleted as flat resources (their `Id` is globally unique, so `titleId` isn't needed to resolve them individually).

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/titles/{titleId}/sources` | list sources for a title |
| `POST` | `/titles/{titleId}/sources` | create a source under a title (`IsPrimary` decided server-side: first source for a title is always primary) |
| `GET` | `/title-sources/{sourceId}` | get one source, with the post it was parsed from (`PostText`), which lists leave out |
| `POST` | `/title-sources/{sourceId}/post` | point the source at a newer post from its channel, via `SourcePostDto { Link, ReleaserName, OriginalDate }`; what was parsed, the tags and the kept post text stay |
| `DELETE` | `/title-sources/{sourceId}` | delete a source (if it was primary, the oldest remaining source is auto-promoted) |
| `POST` | `/title-sources/{sourceId}/promote` | make this source primary, demoting the current primary; idempotent |
| `POST` | `/title-sources/{sourceId}/split` | move a wrongly joined or merged source to a new title named from it, via `SplitSourceDto { SplitBy }`: the new title is looked up afresh, the old one's matching re-queued, and the pair recorded as not duplicates. Returns the new `TitleDto`; 409 for the main source |
| `POST` | `/title-sources/{sourceId}/parsed` | replace what parsing gave the source — names, season, year, tags — via `ParsedSourceDto`, after the bot reparses its post; queues what matching needs |

### `AniList`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/anilist/search?query=` | AniList searched by hand: the five entries whose names are closest to the query, best first, as `AniListEntryDto { AniListId, Name, Year, Format, TrackedBy }`. Closeness is edit similarity over normalized names, plus 0.5 when a name begins with the query; AniList's own order settles a tie. `TrackedBy` is the title that has the entry approved. The bot's `/add` with a name |

### `Duplicates`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/duplicates?state=&titleId=&query=` | proposed duplicate pairs in one `MatchCandidateState` (default `Pending`), likeliest first, in a total order (the bot steps through it by position). `titleId` narrows to pairs involving that title; `query` to pairs where either title matches it as `GET /titles` does: `DuplicateCandidateDto` with both titles' id and name, score, `MatchTier`, state, the evidence lines (code, detail, weight) and when it was detected |
| `POST` | `/duplicates/{id}/merge` | merge a pending pair into the title the reviewer chose, via `MergeCandidateDto { WinnerId, MergedBy }`; the candidate's score goes on the merge record. 400 when the winner is not one of the pair, 404 once the pair is gone |
| `POST` | `/duplicates/{id}/not-duplicate` | record a `NotDuplicate` verdict with the score at decision, via `NotDuplicateDto { DecidedBy }`, and resolve the candidate. Idempotent; 404 for an unknown id |
| `GET` | `/duplicates/verdicts?titleId=` | `NotDuplicate` verdicts whose titles both still exist, newest first in a total order: `VerdictDto { Id, TitleA, TitleB, ScoreAtDecision, DecidedAt, DecidedBy }`. `titleId` narrows to one title's |
| `DELETE` | `/duplicates/verdicts/{id}` | invalidate a verdict given by mistake: deletes it and queues `DetectDuplicates` for both titles. 404 for an unknown id |
| `POST` | `/duplicates/sweep` | queue `DetectDuplicates` for every title — a one-off admin action for when detection has not run or the scorer changed. Returns `SweepResultDto { Titles, Queued }`; a title with a detection job already waiting keeps that one |

### `Notifications`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/notifications` | notifications not dismissed, newest first: `NotificationDto { Id, Kind, Summary, Payload, CreatedAt }` |
| `GET` | `/notifications/count` | how many are not dismissed: `NotificationCountDto { Count }` |
| `POST` | `/notifications/{id}/dismiss` | dismiss one; it is no longer listed or counted. Idempotent; 404 for an unknown id |

### `Status`

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/status` | `CoreStatusDto`: title count, titles by external-id state, and unfinished background jobs per kind (queued, of those retrying, running, and failed with the work still owed: its title exists and no later run succeeded). The bot's `/queue` |

### `DevTools`

Development convenience endpoints for clearing/inspecting state while iterating. Not environment-gated — reachable in any environment this API runs in; gating them is in `todo.md`, since `/dev/reset` is destructive.

| Method | Route | Purpose |
|---|---|---|
| `POST` | `/dev/reset` | delete every title with its sources, duplicate candidates and verdicts, merge records, notifications and background jobs, in one transaction |
| `GET` | `/dev/db-info` | plain-text summary: title/source counts, count of titles missing a primary source (integrity check) |
| `GET` | `/dev/migrations` | plain-text list of applied vs. pending EF Core migrations |
