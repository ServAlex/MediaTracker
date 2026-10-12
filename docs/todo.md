# To do

Everything open in one place: work to do, ideas to evaluate, things to check. The companion
documents keep the design and its reasons; this keeps what is not done yet.

When an item is done, delete it here and record the outcome in the document it concerns. A new
unknown found during a step goes here, not into the plan.

Each item says where it came from and when, so its context can be found.

---

## Before a real deployment

- **`/dev` endpoints are not gated.** `MediaTrackerCore/Program.cs` maps `/dev` outside the
  `IsDevelopment()` block, so `POST /dev/reset` — which deletes every title — is reachable in any
  environment. Gate it, or drop it. *(found 2026-09-25)*
- **Rotate the secrets.** The Telegram bot token and the OpenRouter key were pasted into a chat in
  plain text, and the bot token also showed up in traces on 2026-10-03. They live in the gitignored
  `MediaTrackerTelegramBot/appsettings.Development.json`. Rotate both before anything real.
  *(found 2026-09-25)*
- **Kubernetes manifests for the bot.** Exactly one replica with the `Recreate` strategy: Telegram
  allows a single long-polling consumer, and two pods — even briefly during a rolling update — get
  conflicts and lose updates. No readiness or startup probe is needed (it takes no traffic, starts in
  ~2 s). For liveness, have the worker touch a file after every successful poll and use an exec probe
  on its age (`test $(($(date +%s) - $(stat -c %Y /tmp/alive))) -lt 120`): polling errors go to
  `HandleErrorAsync` and polling carries on, so a revoked token or a stuck call leaves the process
  running and idle, which only a probe notices. An HTTP endpoint is only worth adding if the bot moves
  to webhooks. *(project-overview)*
- **Not designed yet:** authentication, frontend structure, CI/CD. *(project-overview)*
- **Buttons in chat history.** Changing a `ReplyData` variant's shape breaks every button already
  sent; they answer "button expired, regenerate". Fine in development; think before a release
  whether shapes need versioning. *(practices)*

## Bugs and risks

- **Rename and add tag can lose names.** Both `PUT /titles/{id}` the whole title as they read it
  moments before, so a resolution job appending `AlternativeNames` in between loses them. Add and
  remove operations on Core, rather than replacing the title, would fix both — and are what removing
  tags needs anyway. *(found 2026-10-01; add tag 2026-10-07)*
- **A swallowed duplicate enqueue logs as an error.** `BackgroundJobQueue` catches the unique
  violation on `IX_BackgroundJobs_Kind_TargetId`, but EF still logs `fail:` with a full stack trace,
  which shows in `start_bot.sh` output. `INSERT ... ON CONFLICT DO NOTHING` would avoid the exception.
  *(found 2026-10-04)*
- **ONA-first franchises resolve to the sequel.** *Neko to Ryuu* season 1 is an ONA, its announced
  season 2 a TV entry. The depth walk counts only TV entries, so season 1 gets no depth (and no
  first-season bonus) while season 2 counts itself as depth 1 and gets it; and the normalizer folds
  "…Season 2" to a trailing digit, so "The Cat and the Dragon" vs "The Cat and the Dragon Season 2"
  scores 95 %, near-exact. Season 2 won, 60 to 55. Candidate fixes: count ONA/TV_SHORT in the depth
  walk; do not treat a trailing season number as a one-character typo; penalise entries that are
  `NOT_YET_RELEASED` or start after the source's `OriginalDate`. Case kept in
  `MediaTrackerCore.Tests/Data/titles-2026-10-01.json`. *(duplicate-detection)*
- **Supporting evidence alone proposes unrelated pairs.** Season, year and tag agreement add weight
  even when names and ids say nothing. A shared season alone no longer does it — since 2026-10-08 a
  season agreement counts once, +10 — but a shared season and year still reach `Weak` at 20. Possible
  fix: let those signals count *for* a pair only when names match at least loosely or the AniList ids
  match, while still counting *against* it always. *(duplicate-detection)*
- **`ParsedSeason` conflates "season 1" with "not stated".** An explicit season 1 is discarded.
  Making `Season` nullable through the parser, contracts and entity would separate them and let an
  explicit 1 score as a confirmed match. Ripples through `MediaTracker.Ai`, the eval set,
  `MediaTrackerContracts` and a migration. *(duplicate-detection)*
- **Bare trailing digits are not read as seasons.** `Оші но ко 3` parses as season 1. A prompt rule
  is risky — `Steins;Gate 0` and `Mob Psycho 100` end in numbers that belong to the title — so this
  needs an eval case before a rule. *(duplicate-detection)*

## To build

- **Remove a title's own tags from the bot.** Title details' `Add tag ...` adds one; nothing removes
  one. See the rename/add-tag race above for the safer Core shape. *(project-overview)*
- **One way to send title details.** Mostly done: details opened from a list, and every redraw after
  a change, go through `TitleDetailsInList` and a `TitleListMessage` that sends or edits itself.
  Three places still load `TitleDetailsView` and send on their own — `Show details`, `/add`, and a
  list of one in `TitleListPresenter`. *(project-overview)*
- **Reparse a source from its retained post.** A parse that drops a name — seen with
  `#Jidou_Hanbaiki_MVO` — leaves resolution with a poor corpus and no recovery short of deleting and
  re-adding the title. `TitleSource.PostText` and `ReleaserName` hold everything `ParseAsync` needs.
  The reparse will not reproduce the original output. *(duplicate-detection)*
- **Notifications in Telegram.** Raised and listed in Core, never delivered: the bot does not poll
  for them (`DeliveredToTelegramAt` is unused). Planned threshold rule: below *N* detected duplicates
  the message carries the details; at or above *N*, only "detected N duplicates" and a button into
  review, so a large sweep doesn't flood the chat. *N* is not chosen. *(duplicate-detection)*
- **"Searched, found nothing" vs "not yet attempted".** `NoMatch` with no candidates is correct for
  a Ukrainian-only title (AniList holds no Ukrainian names) but looks the same as a job that failed
  silently. Show the difference in the approval UI. *(duplicate-detection)*
- **Tests and an in-solution evaluation for `MediaTracker.Ai`.** Deterministic stages
  (`TagExtractor`, `ParsedReleaseValidator`) tested the ordinary way; `InternalsVisibleTo` is already
  declared for `MediaTracker.Ai.Tests` and `MediaTracker.Ai.Eval`. *(ai-decisions)*

## Cleanups

- **Dead link properties.** `AniListUrl`, `MalUrl`, `AniDbUrl` on the `ExternalIds` entity; the bot
  composes links in `ExternalIdLinks`, and `TitleMapper` only ignores them. *(found 2026-09-25)*
- **Dead registration.** `AddSingleton<TelegramWorker>()` in `TelegramWorkerDiExtension`; only
  `AddHostedService<TelegramWorker>()` in `Program.cs` runs one. Harmless until something injects
  `TelegramWorker` and gets a second poller. *(found 2026-09-25)*
- **`ExternalIds` is both an entity and a Core feature namespace**, so `TitleMapper` needs an alias.
  Renaming the namespace removes it. *(found 2026-09-25)*
- **`TitleDto.ExternalIds` is nullable** "so the bot still reads a Core that predates it" — nothing
  that old is left. Make it required and drop the bot's null checks. *(found 2026-10-11)*
- **`python_api` in Compose** (the `api/` folder, with its own `python_db`) is in no document. Describe
  it in `project-overview.md` or remove it. *(found 2026-10-11)*

## To evaluate

- **Year should outweigh season.** A stated year is precise and does not trip on how a prequel chain
  is numbered; today year is +10/−15 against season +10 (+8 depth against a stated season)/−20.
  Retune with the labelled set. When the year becomes editable, an edit should queue both resolution
  and detection. *(duplicate-detection)*
- **Job re-entrancy.** Approval and merge both trigger recalculation. Not believed to be a problem at
  current scale; if odd behaviour appears, dedupe pending `DetectDuplicates` per title on enqueue and
  enqueue only for the merge winner. *(duplicate-detection)*
- **Cost of recalculation on id approval** — behind `ExternalIds:DetectDuplicatesOnApproval` until
  measured. *(duplicate-detection)*
- **Store `AggregatedNames` for search indexing**, or keep computing the union on read. Computed is
  fine at current scale but cannot be indexed. *(duplicate-detection)*
- **Detection at scale, deferred until needed** *(duplicate-detection)*:
  - vector search — `pgvector` over **synopsis** embeddings, not titles; the only proposed mechanism
    that could catch `Пихкиця` / `Кішка-куряга`; needs the parser to extract a synopsis;
  - `pg_trgm` + GIN for fuzzy lexical matching;
  - an LLM tiebreaker on the `Probable` tier only, weighing supplied evidence, never generating
    candidates — a natural operation #2 for `MediaTracker.Ai`;
  - blocking keys for candidate generation, when all-pairs becomes slow;
  - format detection in the parser: `format` is scored from AniList's side only today.
- **Whether `Core` consumes `MediaTracker.Ai` directly or via the bot.** *(ai-decisions)*
- **Cost and rate-limit ceiling before moving off `:free` model slugs.** A paid slug would also let
  `RequireStructuredOutputProvider` be turned on. *(ai-decisions)*
- **Expose the validator's repairs to callers** (today `Debug` logs only), if the bot ever needs to
  flag a low-confidence parse. *(ai-decisions)*
- **Duplicate review message design** is a first draft, to be refined. *(duplicate-detection)*
- **`/queue`'s two kinds of "failed".** Forwards count failures since the bot started; Core's jobs
  count those still failed now. Rename the forwards one ("failed since start") if it misleads.
  *(raised 2026-10-08)*
- **Deep-link shortcuts.** Put a one- or two-character link in message text that acts on a title,
  instead of spending an inline-keyboard button: `https://t.me/<bot>?start=<payload>` inside an HTML
  anchor sends `/start <payload>` when tapped. Payload up to 64 characters of `A-Z a-z 0-9 _ -`.
  Tempting because keyboards cap at 8 buttons a row and 100 a message, and text links have no limit —
  a 50-title page where every line is tappable is only possible this way. Likely blocker: the link
  opens the *private* chat with the bot, so in a group it pulls the user out and the reply lands in
  the DM (`?startgroup=` only offers to add the bot to a group); and there is no callback query, so no
  spinner, no answer, no editing the message the link is in. **To check first:** send
  `t.me/<bot>?start=test123` into the group and see what a tap does once the bot is already started.
  If adopted, everything arrives as `/start`, so it needs a sub-router keyed on a payload prefix.
  *(raised 2026-09-27)*
