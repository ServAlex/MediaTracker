# To do

Everything open in one place: work to do, ideas to evaluate, things to check. The companion
documents keep the design and its reasons; this keeps what is not done yet.

When an item is done, delete it here and record the outcome in the document it concerns. A new
unknown found during a step goes here, not into the plan.

Each item says where it came from and when, so its context can be found.

---

## Before a real deployment

- **`/dev` endpoints are not gated.** `DevToolsGroup` maps `/dev` in every environment, so `POST /dev/reset` — which deletes every title and all kept about them — is reachable in any
  environment. Gate it, or drop it. *(found 2026-09-25)*
- **Rotate the OpenRouter key.** It was pasted into a chat in plain text, and production uses it too
  (the secret `media-tracker` in cluster-configs). The production bot's token was rotated on
  2026-10-26; development now runs its own bot, @media_tracker_bot, whose token is in the
  gitignored `MediaTrackerTelegramBot/appsettings.Development.json`. *(found 2026-09-25)*
- **Not designed yet:** authentication, frontend structure, CI/CD. *(project-overview)*
- **Buttons in chat history.** Changing a `ReplyData` variant's shape breaks every button already
  sent; they answer "button expired, regenerate". Fine in development; think before a release
  whether shapes need versioning. *(practices)*

## Bugs and risks

- **ONA-first franchises resolve to the sequel.** *Neko to Ryuu* season 1 is an ONA, its announced
  season 2 a TV entry. The depth walk counts only TV entries, so season 1 gets no depth (and no
  first-season bonus) while season 2 counts itself as depth 1 and gets it; and the normalizer folds
  "…Season 2" to a trailing digit, so "The Cat and the Dragon" vs "The Cat and the Dragon Season 2"
  scores 95 %, near-exact. Season 2 won, 60 to 55. Candidate fixes: count ONA/TV_SHORT in the depth
  walk; do not treat a trailing season number as a one-character typo; penalise entries that are
  `NOT_YET_RELEASED` or start after the source's `OriginalDate`. Case kept in
  `MediaTrackerCore.Tests/Data/titles-2026-10-01.json`. *(duplicate-detection)*
  *Tensei Shitara Ken Deshita* is worse: AniList lists both seasons as ONA, so neither gets a
  season position, and an "s2" title was once resolved to season 1 (2022). How it was found is
  unknown — the title's sources hold only "Моє переродження в меч", which AniList does not find.
  *(found 2026-10-13)*
  Counting ONA in the depth walk was tried on 2026-10-14 and not kept. Season markers already settle
  the ONA chains that state a season, so it fixed no match among 69 titles; it gave 11 a depth and
  made two worse: *Monogatari Off & Monster Season* and *False Memory* are continuations of long ONA
  chains, so the depth of 2 and more cost −5 against an unstated season, and a 2026 "Shin Episode"
  won the first (tag name starting its title, +10 for the post year) while the second tied. Both
  point at the −5 for depth against silence rather than at counting ONA.
- **Supporting evidence alone proposes unrelated pairs.** Season, year and tag agreement add weight
  even when names and ids say nothing. A shared season alone no longer does it — since 2026-10-08 a
  season agreement counts once, +10 — but a shared season and year still reach `Weak` at 20. Possible
  fix: let those signals count *for* a pair only when names match at least loosely or the AniList ids
  match, while still counting *against* it always. *(duplicate-detection)*
- **`ParsedSeason` conflates "season 1" with "not stated".** An explicit season 1 is discarded.
  Making `Season` nullable through the parser, contracts and entity would separate them and let an
  explicit 1 score as a confirmed match. Ripples through `MediaTracker.Ai`, the eval set,
  `MediaTrackerContracts` and a migration. *(duplicate-detection)*

- **A source pointed at a newer post keeps the old post's text.** `POST /title-sources/{id}/post`
  changes the link, releaser and date, as the `PUT` it replaced did, but not `PostText`, names or
  tags, so Extras → Reparse source parses the old post. Send the new post's text too, and decide
  whether its parse should replace the old one. *(found 2026-10-13)*

- **A bracketed season stays in a name.** `Монолог травниці (сезон 3)` once came back from Super VL
  with the marker in the name; the validator's season-suffix regex covers `, 3 сезон`, `сезон 3`,
  `S3` but not the bracketed form. *(found 2026-10-27)*

## To build

- **Set a title's season and year by hand.** Both come only from the parser, per source; a wrong one
  is fixed today by reparsing, which may answer the same. An edit should queue resolution and
  detection again (see "Year should outweigh season"). *(raised 2026-10-28)*

- **Treat a near tie as a tie.** A tie for first is now left unmatched for a human to pick from
  the candidates; a winner only a few points ahead is as arbitrary. Choose the margin from the
  stored candidates of real titles before adding it. *(found 2026-10-13)*

- **Notifications in Telegram.** Raised and listed in Core, never delivered: the bot does not poll
  for them (`DeliveredToTelegramAt` is unused). Planned threshold rule: below *N* detected duplicates
  the message carries the details; at or above *N*, only "detected N duplicates" and a button into
  review, so a large sweep doesn't flood the chat. *N* is not chosen. *(duplicate-detection)*
- **An in-solution evaluation for `MediaTracker.Ai`.** The deterministic stages are tested in
  `MediaTracker.Ai.Tests`; scoring the model's output against a labelled set needs a project of its own
  and model access. `InternalsVisibleTo` is already declared for `MediaTracker.Ai.Eval`. *(ai-decisions)*

## Cleanups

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
- **A "looks right" mark for `/listMultipleSources`,** so a reviewed title leaves the list until it
  gets another source. Details know which list opened them, so the button can show only there and
  not on every title with several sources. Newest join first may make it unnecessary.
  *(raised 2026-10-28)*
- **The video's file name as a parser hint.** A post whose file is a video carries its `file_name`;
  photos do not. About half hold a romaji title, often with season and episode
  (`Kizu darake Seijo yori Houfuku wo Komete S01E01.mp4`, `ShiWa&майже_студія_Line'O_Clevatess_Ii_S02S08.mp4`),
  the rest a code (`iruma4_01-online.mp4`) or the Ukrainian name again. Passing it to the model, marked
  as noisy, could give AniList a name it finds and the season a caption leaves out. Score it with
  `evaluate-parser`; the eval cases need the file names first. *(raised 2026-11-01)*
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
