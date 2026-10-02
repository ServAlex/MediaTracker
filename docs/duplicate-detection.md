# Duplicate Detection & External IDs — Decisions

Companion to `project-overview.md` and `ai-decisions.md`. Covers external-ID enrichment, duplicate detection, and merging.

## Purpose

The same series arrives from several release teams under names that may share no characters. `Пихкиця` and `Кішка-куряга` are two Ukrainian fan translations of one show. Detection must therefore rest on evidence other than string similarity, and because no evidence is conclusive, every merge is **proposed** and manually approved.

Two entry points, one mechanism:

1. A title is created with a source → resolution and detection run in the background.
2. The user triggers a sweep over the whole database.

Both enqueue the same jobs. There is no separate "batch" implementation.

---

## External IDs

### Resolver: AniList GraphQL

**Decision: AniList GraphQL resolves names to IDs. AniDB's API is not called at all.**

AniDB was the original plan (there is a .NET wrapper at `Vagab0nd/AniDB.Api`) and was rejected on its rate limits. Per AniDB's own HTTP API definition: no more than one page every two seconds, requesting the same dataset more than once a day risks a ban, and the API must not be used to "download" AniDB. The practical ceiling is lower than the stated rate — a FileBot developer reported a ban after roughly 250 HTTP API requests, clearing only after days of silence, and FileBot now self-imposes 5 requests/minute, 200/24h, and a 6-day cache. Shoko enforces the same one-page-per-two-seconds rule.

Beyond the limits, AniDB is the wrong shape: it is built for *"I have an AniDB ID, give me data"*, not *"here is a mangled Ukrainian title, what is this?"* Its search surface is a bulk titles dump, not a fuzzy endpoint.

AniList is free, designed for search, matches across romaji / English / native / synonyms, and returns `season`, `seasonYear`, `format`, `episodes`, and `relations` in one query.

### Cross-mapping: arm-server

**Decision: AniDB and MAL IDs come from a local cross-reference join, not from those services' APIs.**

`Fribb/anime-lists` publishes per-entry joins across `anidb_id`, `anilist_id`, `mal_id`, `kitsu_id` and others. `BeeeQueue/arm-server` consumes that data, refreshes every 24 hours, ships a Docker image, and layers manual correction rules over known-bad mappings. It runs as a Compose service alongside the rest of the stack.

Resolution therefore costs **one AniList query**; every other ID is a local lookup. No AniDB rate limit, no ban risk, no cache-invalidation design.

**Risk to monitor:** `manami-project/anime-offline-database`, a major upstream input to Fribb's lists, reportedly stopped updating around July 2026. Fribb's repository still showed recent activity as of August 2026. Verify both are current before depending on them; self-hosting arm-server means a degraded upstream fails gradually rather than suddenly.

### Resolution state

**Decision: resolution is provisional by default.**

The top-scoring AniList candidate is written immediately with `ResolutionState = Provisional`; the full candidate set is retained. An unresolved title contributes nothing to detection, whereas a wrong-but-flagged ID is visible and recoverable.

`ResolutionState` is **load-bearing evidence**, not metadata. Matching ID is decisive only when *both* sides are `Approved`. If either is provisional, the same ID is strong evidence that still goes to review — otherwise two titles resolved to the same wrong entry would auto-merge silently, which is the one failure that is expensive to undo.

**Decision: an AniList id may be held by any number of titles provisionally, but approved by only one.** The partial unique index covers `AniListId` only where `State = 'Approved'`. The resolver therefore always writes its winner, even when another title already holds that id, so both titles show the entry and detection sees the shared id as evidence.

**Approving an id that another title already has approved merges into that title.** Two approved holders of one id are by definition the same title — one AniList entry is one title here, per season like the entries themselves — so the approval is the confirmation, and the index guarantees the state never persists unmerged. The title approved first wins; the approve response says which title survived. A concurrent approval that loses the race on the index is retried as a merge, not surfaced as an error.

This replaces the earlier rule that a second title backed off to `NoMatch` when its winner was taken: that made the shared id — the strongest evidence there is — invisible to both the user and detection.

Approving a provisional ID re-enqueues duplicate detection for that title. Behind `ExternalIds:DetectDuplicatesOnApproval` (on by default), until the cost is measured in practice.

---

## The three seasons

Three unrelated quantities were previously all called "season". They are separate fields:

| Field | Source | Used for |
|---|---|---|
| `AiringSeason` + `AiringYear` | AniList `season` / `seasonYear` | Display — "Spring 2026" |
| `SequelDepth` | Position in the AniList prequel chain | Matching only |
| `ParsedSeason` | The release text, via `IReleaseParser` | Matching; seeds the display name |

### Why they can't be collapsed

`SequelDepth` is not a season label. Walking the prequel chain for *Attack on Titan Final Season Part 2* gives 6 — the chain being season 1, 2, 3, 3 part 2, final season, final season part 2 — but nobody calls it "season 6". It is a comparable integer, not a name.

`AiringSeason` is a calendar quarter and unrelated to ordinal position.

### AniList naming is inconsistent

Confirmed examples:
- *Date A Live* season 5 is titled **Date A Live V**, with "Date A Live Season 5" only in synonyms.
- *Attack on Titan* season 2 is titled **Shingeki no Kyojin Season 2**, with "Attack on Titan Season 2" in the English field.

Consequences: search must cover **all** title variants including synonyms, and normalization must fold Roman numerals (`V ↔ 5`, `II`, `III`, `IV`) as well as strip `Season N` / `N сезон`.

### `ParsedSeason = 1` means "unspecified"

The parser defaults to `1` when the text is silent, so `1` is indistinguishable from unknown. Scoring must treat it as **near-neutral** — never as agreement, never as conflict.

This matters precisely where naming is hardest. A post for *Final Season Part 2* contains no digit, so `ParsedSeason` is `1` while `SequelDepth` is `6`. A naive mismatch penalty would fire against a correct match.

The parser's default stays as it is; this is a matching-layer rule.

**But "unspecified" is not "no evidence".** Release teams rarely write "season 1", so silence usually *does* mean a first season. Scoring nothing at all systematically disadvantaged first seasons: a season-3 candidate could claim a confirmed-match bonus while the correct first-season entry earned nothing from evidence that was equally available. Silence therefore scores a modest positive against `SequelDepth == 1`, and a mild negative against a deeper entry — mild because silence can also mean the parser missed a marker it should have caught (`Оші но ко 3` yields 1 today).

This requires `SequelDepth` for candidates whose parsed season is unstated, so resolution scores in **two passes**: cheaply for every search result, then again with a depth walk for the leading few. That gives every finalist the same evidence and issues fewer queries than computing depth for a whole page of results.

**The walk stops as soon as the comparison is decided.** Scoring never uses the depth value, only whether it equals the parsed season, so a walk capped at `parsedSeason + 1` answers the question exactly as well as an exhaustive one: "at least 3" cannot equal 2. Mismatches — the majority — terminate after a hop or two rather than climbing an entire franchise. Against an unstated season the cap is 1, so a single hop settles it: does a TV prequel exist or not?

Nothing is lost by being wrong faster. A second season titled without a numeral (`Story: The Continuation`) parses as season 1 and scores −5 either way; the capped walk simply reaches that verdict in one query instead of the whole chain.

The **winner** is then re-walked without a cap, because its depth is persisted on `Title` and compared against other titles during duplicate detection, where a bound is not comparable. Candidates whose walk stopped early store `null` rather than a misleading number; their evidence line reads "at least N".

**Depth walks are memoized by AniList id.** Sequel candidates share a prequel chain by construction — a search for "Jidou Hanbaiki" returns seasons 1, 2 and 3, and walking season 3 already fetches the other two. A completed walk also numbers the entire chain in one pass, so all three depths are settled by the first walk and the other two never happen. Roughly halves the requests for that franchise and cuts Attack on Titan's from about twenty to eight.

Keyed by **AniList id, not by our `Title`**: depth is a property of their entry, and while candidates are still being scored we do not know which one is ours. A counter cached on our own row could not answer the question being asked.

**`SequelDepth` is null for anything that is not a TV entry.** "Which season is this" is meaningless for a movie or a special, and answering anyway produced noise — the *Attack on Titan* specials reported depths of 1 and 7 depending on where they sat in the chain. The walk still *traverses* non-TV entries, though: *Uma Musume: Pretty Derby Season 3*'s immediate prequel is a special, and stopping at it reported season 3 as season 1.

### `ParsedSeason` and `Year` live on the source

Both are per-source data. Two sources for one title can legitimately disagree — one states season 2, another is silent and yields 1.

- **`ParsedSeason`: maximum across sources**, treating 1 as unspecified, so a single well-labelled source rescues the comparison and silent ones don't drag it down.
- **`Year`: earliest across sources.** AniList reports the original airing year, so a later re-release or a back-catalogue repost should not outvote the source that recorded the original.

Neither field exists on `Title`.

**Both must actually be populated at import**, or the corresponding evidence is unreachable. `ParsedRelease` carries `Season` and `Year`; if the `ParsedRelease` → `CreateTitleSourceDto` mapping drops them, the scorer silently scores nothing for those signals rather than failing — the same output shape as a genuine absence of evidence.

---

## Names

Four fields, each with one job:

| Field | Stored? | Contents |
|---|---|---|
| `Title.Name` | yes | Display name. Seeded at creation from the first source name; user-editable |
| `Title.AlternativeNames` | yes | Names from the external source (AniList), plus edited `Name`s rescued during merge |
| `TitleSource.Names` | yes | Priority-ordered names as parsed from that source's post |
| `AggregatedNames` | **no — computed** | Union of `Title.AlternativeNames` and every `TitleSource.Names`. The matching corpus and the display list |
| `Title.Tags` | yes | **User-curated.** Franchise grouping. Never derived |

Keeping the existing `Name` and `AlternativeNames` names makes this an additive change: no column renames, no DTO breakage. Only what *writes* to `AlternativeNames` changes.

**`AlternativeNames` is append-only from machine writers.** External-ID resolution adds AniList names to it and must never replace the list, or a re-resolve discards user-entered names and names rescued during a merge. `PUT /titles/{id}` needs the same care — a wholesale overwrite from the frontend would drop machine-added entries.

`AggregatedNames` is a `[NotMapped]` property on the `Title` entity, so the resolver's search corpus and `TitleDto` (mapped by name) share one definition. It is only complete when `Sources` is loaded unfiltered. If the user never edits `Name`, that name also appears in the union via its source — accepted, not worth de-duplicating.

**`Title.Tags` stays curated.** Tags were introduced to replace `RelatedTitles` for franchise grouping and are user-authored. Recomputing them from sources would wipe that on every import. Source tags remain on `TitleSource.Tags` — Core's title search already queries both separately.

### Display name

`Title.Name` is the display string, composed once at creation as `$"{name}, {n} сезон"` when `ParsedSeason > 1`, and hand-editable afterwards.

This is the **only** place a season marker is stored in text. Names used for matching never carry one. Odd cases like *Final Season Part 2* are fixed by editing `Name`, not by a rule.

---

## Raw post retention

**Decision: the original post text is stored on the source itself, as `TitleSource.PostText`.**

`ParseAsync` takes the channel name and the text. The channel name is already `TitleSource.ReleaserName`, as are the link, channel id and dates, so the text is the only part of the parser's input that was not kept. Storing it once, on the source, avoids a second copy of fields the source already holds.

Normal flow registers **one post per source per season** — a source is forwarded once to record which team's release is being tracked, not once per episode — so one text per source is enough.

Titles registered before `PostText` existed have none.

**Reprocessing does not reproduce the prior parse.** The LLM is non-deterministic and the model and prompt will have changed. The raw record supports human recovery and re-deriving something reasonable; `TitleSource.Names` stays materialized as the record of what was actually decided.

Secondary benefit: every imported post becomes a candidate case for the parser eval set, which currently holds 16 hand-copied examples.

### What a catastrophic merge costs

This supersedes the earlier recovery plan (delete everything, manually re-forward messages from private groups). With raw posts retained, recovery is a reprocess over data already held — no forwarding, no manual navigation.

Unrecoverable on a bad merge: **`Status`, an edited `Name`, and user-defined `Tags`.** Everything else re-derives. This is accepted, and it lowers the risk calculus on merges generally.

`Name` gets one specific protection: on merge, if the loser's `Name` is not already in the union, it is appended to the winner's `AlternativeNames`. An unedited `Name` survives anyway via its source's names; an edited one exists nowhere else.

---

## Detection pipeline

```
candidate generation → scoring → evidence + score + tier → review → merge
```

### Retrieval

AniList's own search tolerates fuzziness poorly on long strings — `Futsutsuka na Akujo dewa Gozaimasu ga: …` returns nothing because AniList writes `… de wa …`, and one space suppresses the whole entry. Resolution therefore retries with progressively shorter forms of the name: the full string, then the part before a colon or dash, then the first three words. Scoring still runs on the full name, so a loose query widens what gets considered without letting it produce a confident wrong answer.

### Ingest-time check

A coarse pre-check, not part of the pipeline. Before registering a forward, the bot asks `GET /titles/same-release` with the parsed names and season. Core treats a title as the same release when one of its `AggregatedNames` equals a parsed name after `NameNormalizer.NormalizeCompact` — so `Mairimashita! Iruma-kun` meets `Mairimashita Iruma kun`, and `Dai Dai Dai Daisuki` meets `Daidaidaisuki` — **and** its highest source `ParsedSeason` equals the parsed season — names carry no season, so without that a sequel's post would join the first season. One match gets the post as a new source (or "title already exists" if that channel is already a source); several are reported and nothing is registered; none creates a title.

It catches only teams that publish the same name up to punctuation and spacing, typically the romaji one. Differently translated names still become separate titles for the pipeline below to find.

### Candidate generation

All-pairs. At a few thousand titles this is millions of short-string comparisons — milliseconds. Blocking keys are an optimization to add when the cost is felt; premature blocking silently loses recall.

`DetectDuplicatesHandler` scores its title against every other and keeps one `TitleMatchCandidate` per pair that clears the floor, ordered by `PairOrder` (uuid byte order, as Postgres compares them). A re-run rewrites the same row; a pending candidate that falls below the floor is removed; a pair with a verdict is skipped, and a candidate already reviewed is left as reviewed while its verdict stands. A reviewed candidate whose verdict is gone — invalidated as a mistake — is proposed again as if never reviewed, notification included. A merged-away title's candidates are deleted with it by the foreign key, so `MatchCandidateState.Stale` is not used.

### Scoring

Evidence is a **list of facts**, and the score is derived from it. A reviewer needs to see why:

> Romaji exact after normalization; `SequelDepth` 2 = 2; `AiringYear` 2025 = 2025; AniList IDs differ (both provisional).

not a bare `0.87`. Both are shown — the number for sorting and thresholds, the evidence for the decision.

Starter weights, **to be tuned against the labelled set**:

| Evidence | Weight |
|---|---|
| External ID match, either `Provisional` | +45 |
| External ID conflict, both `Approved` | −40 |
| External ID conflict, either `Provisional` | −15 |
| Name similarity ≥ 0.999 (exact after normalization) | +40 |
| Name similarity ≥ 0.92 | +32 |
| Name similarity ≥ 0.85 | +24 |
| Name similarity ≥ 0.75 | +12 |
| `SequelDepth` equal (both known) | +10 |
| `SequelDepth` differs (both known) | −20 |
| One side's `SequelDepth` equals the other's `ParsedSeason` > 1 (depths not both known) | +10 |
| One side's `SequelDepth` differs from the other's `ParsedSeason` > 1 (depths not both known) | −20 |
| `ParsedSeason` equal, both > 1 | +10 |
| `ParsedSeason` differs, both > 1 | −20 |
| `ParsedSeason` 1 on either side | 0 |
| Year equal (`AiringYear`, else the earliest source `Year`) | +10 |
| Year differs by more than 1 | −15 |
| Source tag overlap after normalization | +5 |

Tiers as bands over the score:

| Tier | Meaning |
|---|---|
| `Strong` | ≥ 70. Review, pre-selected for approval |
| `Probable` | 40–69. Review |
| `Weak` | 20–39. Surfaced, mostly rejections expected |
| — | < 20. Discarded, not stored |

The depth-against-stated-season rows are the resolver's comparison applied between titles. Without them a resolved season 1 and an unresolved season 4 of the same show share an exact name and nothing else, and land in review. `DuplicateScorer` implements the table; the score is clamped to 0–100.

Detection never produces `Certain`: two approved matching ids cannot coexist, because approving the second one merges it (see *Resolution state*). The tier is that merge, made at approval time.

**No signal is a veto.** ID conflict in particular is a penalty, not an exclusion: with fuzzy resolution a wrong ID on either side would otherwise permanently block a correct merge, invisibly.

### Verdict store

`TitleMatchVerdict(TitleAId, TitleBId, Verdict, ScoreAtDecision, DecidedAt)`, ordered by ID so `(A,B)` and `(B,A)` cannot both exist.

`NotDuplicate` suppresses the pair permanently. Without this the sweep re-surfaces every rejected pair on every run and the queue becomes noise. `ScoreAtDecision` is kept so that if the scorer later becomes far more confident about a rejected pair, it can be re-asked deliberately.

### Merge

Sources stay separate and relink to the surviving title:

0. **Demote the loser's primary source** (`IsPrimary = false`) no later than relinking. `TitleSources` carries `UNIQUE (TitleId) WHERE IsPrimary = true`, so repointing a second primary at the winner violates it. Postgres unique indexes are not deferrable, so this cannot be fixed up later in the same transaction. `TitleMerger` does 0 and 1 in **one `UPDATE`**: each row leaves the partial index as it moves.
1. Loser's `TitleSource` rows repoint to the winner (`TitleId`).
2. Winner's `AlternativeNames` gains the loser's `AlternativeNames` and the loser's `Name`, de-duplicated case-insensitively. Whether `Name` was edited is not tracked and does not need to be: an unedited one only adds its season-suffixed form, which normalization folds anyway.
3. `Title.Tags` (curated) and `Title.ExternalLinks` are unioned.
4. `Status` — winner's, unless the winner is `NotDecided` and the loser is not. **External ids** — winner's, unless the loser's are `Approved` and the winner's are not: then the winner takes the loser's ids, approval, airing season and year and sequel depth. A merge says the two are one title and an approval says someone checked the id, so a checked id survives whichever side it was on. Two different approved ids cannot both be right; the winner's stays, the loser's is in the snapshot.
5. `TitleMergeRecord` written with a pre-merge snapshot: the loser's own fields, its external ids and approval, and which sources were its. `ScoreAtMerge` is null unless detection proposed the merge.
6. The loser's `NotDuplicate` verdicts are copied to the winner — "not a duplicate of X" said of the loser holds for the winner, since they are one title. Copied, not moved, so the original stays on record. Skipped when the pair already has a verdict, and when X is the winner itself: merging a pair once judged distinct overrules that verdict. Detection removes a pending candidate whose pair has since gained a verdict.
7. Loser deleted, last. If the winner takes the loser's approved id, the loser first gives up its approval, since only one title may hold an id approved; the snapshot still records it as approved.
8. `DetectDuplicates` enqueued for the winner — its names changed.

Two entry points: approving an id another title already has approved (automatic, see *Resolution state*), and `POST /titles/{id}/merge-into/{targetId}`, which review will use.

The whole sequence runs in one transaction; step 8 runs after the commit, because the job queue saves through the same context and a swallowed duplicate-enqueue would abort the transaction. The winner keeps whichever source was already its primary.

Because `AggregatedNames` is computed from sources, most of the merge is just step 1.

**Merging improves future matching.** The surviving title now carries both fan translations, so later candidates matching either name will hit.

---

## Notifications

`Notification` lives in `core_db` and is exposed via the API. What the user wants from notifications is not settled — they matter once there is a web frontend — so this is the minimum, to be refined:

- **Raised** by duplicate detection when a pending pair first reaches `Strong`: created at that score, or lifted to it by a re-run. A re-run that leaves it `Strong` raises nothing. Kind `DuplicatesDetected`; the payload carries the candidate id, both title ids and the score.
- **Dismissed** by `POST /notifications/{id}/dismiss`, which stamps `DismissedAt`. A dismissed notification is neither listed nor counted. Dismissing is the only state a notification has.
- **Not tied to the candidate.** A pair later merged or rejected leaves its notification until someone dismisses it.

Not built yet: the bot polling for undelivered notifications (`DeliveredToTelegramAt` is unused), and the rule below.

**Threshold rule (planned):** below *N* detected duplicates the Telegram message carries the details. At or above *N* it carries only "detected N duplicates" plus a reply-keyboard button into the review flow, so a large sweep doesn't flood the chat.

### Review UI

**Telegram first.** Bulk review over a reply keyboard is awkward, and the fix is workflow design (one-at-a-time, or paginated) rather than a different surface. Web review comes later.

---

## Background jobs

`BackgroundJob(Kind, TargetId, State, Attempts, NextAttemptAt, HeartbeatAt)` plus a `BackgroundService` poller. No Hangfire or Quartz — consistent with the solution-wide minimal-dependency preference.

Three mechanics worth stating, because they interlock:

- **Claiming** is a single `UPDATE ... WHERE Id = (SELECT ... FOR UPDATE SKIP LOCKED LIMIT 1) RETURNING *`. Atomic, and safe if Core ever runs more than one replica.
- **Enqueue dedupe** is the partial unique index on `(Kind, TargetId)` filtered to `Pending`/`Running`. A duplicate enqueue is a swallowed unique violation rather than a read-then-write race — which settles the re-entrancy open item for the common case.
- **Stale reclaim** returns `Running` jobs with an old heartbeat to `Pending`. This is not optional: the dedupe index covers `Running`, so a job abandoned by a crashed process would otherwise block its target from ever being queued again.

The processor is **event-driven**. An enqueue signals it directly; otherwise it sleeps until the earliest pending `NextAttemptAt`, so a backoff wakes it exactly when due rather than on a fixed tick. A capped idle interval remains as a backstop for the three things no enqueue can signal: a crash leaving a job abandoned, rows already in the table at startup, and — if Core ever runs more than one replica — work enqueued by another instance. Stale sweeping runs on its own slower cadence, since nothing signals a crash but nothing needs it checked every wake either.

Retries keep the job in `Pending` with `NextAttemptAt` pushed forward, so backoff and dedupe coexist. Only after `MaxAttempts` does a job park as `Failed`, at which point the target becomes enqueueable again.

Job kinds: `ResolveExternalIds`, `DetectDuplicates`.

**When the matching corpus changes, `ResolveExternalIds` is enqueued if no human has approved a resolution yet, and `DetectDuplicates` directly if one has** (`MatchingInputChanged`). Resolution queues detection when it completes, so either way detection runs on the changed data.

| Trigger | Condition |
|---|---|
| Title created | always (resolution — a new title is never approved) |
| Title updated | `Name` or `AlternativeNames` changed |
| Source added to a title | always |
| Source updated | its `Tags` changed — the only field of the update that matching reads |
| Manual retry endpoint | resolution only, and only when state is not `Approved` |

Promoting a source changes nothing matching reads and queues nothing. Deleting one queues nothing either, by choice: a pending candidate that rested on its names stays until the title's next detection run.

A hand-corrected `Name` is often exactly what an earlier failed resolution needed, so editing it is a first-class trigger — and `Name` therefore leads the search corpus, ahead of machine-derived names. `Approved` short-circuits resolution in all of them: a human decision outranks anything re-resolution could infer, and re-running would either confirm it or silently overwrite it. Detection still runs, since the pairs a title forms change with its names whether or not its id is settled.

Rapid successive edits collapse via the enqueue-dedupe index rather than queuing a job each. Deduping against a **`Pending`** job is free — it has not read anything yet. Deduping against a **`Running`** job is not: that run loaded its data at claim time and cannot see the change, so the enqueue sets `RequeueRequested` and the processor returns the job to `Pending` on completion instead of marking it `Succeeded`.

Without that flag the change is lost outright rather than merely delayed. The motivating case: `POST /titles` enqueues resolution, the enqueue signals the processor immediately, the job reads a title with no sources yet, and the source's `POST` moments later is swallowed by the dedupe index — leaving the title permanently resolved against no sources, with nothing left to trigger a re-run.

**Titles are therefore created with their first source in one request.** The parser produces both from one post, so splitting them into two calls was an artefact of the endpoint shape; nesting them puts title and source in one transaction and enqueues once, afterwards. `POST /titles/{titleId}/sources` remains for adding another team's release later.

Completion enqueues `DetectDuplicates` regardless of the resolution outcome — an unresolved title still has names, years and parsed seasons to match on, so resolution improves detection rather than gating it. A user-triggered sweep enqueues `DetectDuplicates` across the database. Approving a provisional ID re-enqueues detection for that title. Nothing blocks title creation — external resolution is slow, and a user adding a source should not wait on it.

---

## Normalization

Applied before any name comparison:

- Lowercase; strip punctuation and separators; collapse whitespace.
- **Fold** any trailing season marker to a bare number rather than stripping it: `Season 5`, `5 сезон`, `S5` and the Roman numeral `V` all become `… 5`. Both branches must produce the same shape or they never meet — *Date A Live V* is AniList's title and *Date A Live Season 5* exists only in its synonyms.
- The number is kept, not deleted. Deleting it would make season 1 and season 5 normalize identically, and `ParsedSeason` cannot be relied on to separate them: it defaults to 1 whenever the release text is silent.
- **Compare compact forms** (whitespace removed) as well: romaji word segmentation is unstandardised, and `Futsutsuka na Akujo dewa` vs `… de wa` differs by one space.
- Romaji folding: macrons (`ō` → `o`, `ū` → `u`), long vowels (`ou`/`oo` → `o`, `uu` → `u`), hyphens and honorific separators (`Kishi-sama` → `Kishi sama`).

Aggressive folding is safe for romaji: false collisions between distinct series are rare.

**Season-augmented comparison.** Names are stored without a season, but AniList puts the season *in* the title — season two of *Clevatess* is "Clevatess Season 2" in English and "Clevatess II: …" in romaji. Comparing the bare name scores the **correct** entry lower than the wrong one, because season one matches exactly; the name signal then argues against the answer sequel depth argues for. Resolution therefore compares `"<name> <season>"` as an extra variant whenever `ParsedSeason > 1`, which normalizes to the same shape as AniList's own marker. Appended, never substituted: many sequel entries carry no season marker in any title field and still have to match the bare form.

**Name comparison is graded, not binary.** Levenshtein similarity over the compact normalized forms, taking the best pair across both name sets. Exact-or-nothing scoring loses most of the real signal — a release team's transliteration differing from AniList's by one character (`Tabidachi no Yoak` vs `Tabidachi no Yoake`) is the same title, and a containment check scores it barely above unrelated.

**Truncation is scored separately from spelling drift**, because edit distance cannot see it. Hashtags routinely shorten long titles — `#Jidou_Hanbaiki` stands for `Jidou Hanbaiki ni Umarekawatta Ore wa Meikyuu wo Samayou` — and a 12-character prefix against a 45-character title scores near zero on edit distance despite being unambiguous. When one normalized name contains the other, the fraction of the longer form covered is scored instead, with a prefix ranked above a mid-string match since truncation happens at the end. A minimum length of eight characters keeps short words from matching by coincidence.

Containment is deliberately capped below the "close" similarity band: a prefix matches *every* season of a show equally, so it exists to lift the right candidates over the confidence floor and let season and year evidence discriminate between them. This matters most for Ukrainian-primary titles, where AniList holds no Ukrainian name at all and the romaji name — the one most likely to have been shortened into a tag — is the only one that can match.

---

## Phases

| Phase | Contents | Status |
|---|---|---|
| 0 | Entity groundwork — no behaviour | Done |
| 1 | Background job infrastructure | Done |
| 2 | AniList resolution + arm-server cross-mapping; external links and airing season | Done |
| 3 | Provisional-ID approval flow | Done |
| 4 | Core test project, merge, approval-merge, duplicate scoring | Planned, below |
| 5 | Notifications | Started: raised for pairs reaching `Strong`; list, count and dismiss endpoints. Delivery to Telegram not built |
| 6–7 | Review in Telegram: candidates and verdicts, merging and rejecting from the bot | Done; the message design is to be refined |

Merge moved ahead of scoring: once approving a shared id merges, merge is the first thing approval needs, and building it first means no interim behaviour for the approval path.

### Phase 4 plan

1. **Done.** **Add `MediaTrackerCore.Tests`** with a Postgres fixture running Core's real migrations (the bot's `BotDatabaseFixture` pattern). *Check:* a smoke test — migrations apply, `GET /titles` answers — passes; the bot suite still passes.
2. **Done.** **Merge in Core** — a service plus `POST /titles/{id}/merge-into/{targetId}`, implementing *Merge* above. *Check:* integration tests per rule: winner keeps its primary, loser's sources arrive non-primary, names and tags unioned, status rule, merge record written, `DetectDuplicates` enqueued for the winner; merging into itself is 400, a missing id 404, a failure part-way leaves both titles untouched.
3. **Done.** **Approve returns a result** `{ TitleId, MergedInto? }`, always `null` from Core for now; the bot rewrites the details message either as today or, when merged, as the surviving title's details with a merged-into line. *Check:* both projects build; existing approval fixtures unchanged; a new fixture pins the merged case.
4. **Done.** **Provisional ids shared, approved ids unique** — index filtered to `Approved`, resolver always writes its winner, approving a held id merges via step 2. *Check:* integration tests for approve with and without an approved holder, and for the lost race; re-forwarding two titles with one AniList entry gives both a provisional id, and approving both leaves one title with both sources.
5. **Done.** **`DuplicateScorer`**, pure, per *Scoring* above, never producing `Certain`. *Check:* unit tests over the labelled pairs (see *Evaluation*) land in their expected tiers.
6. **Done.** **`DetectDuplicates` handler** writing `TitleMatchCandidate` rows. *Check:* `DetectDuplicates` jobs reach `Succeeded`; integration tests: one row per pair, ordered `A < B` the way Postgres orders uuids, re-running is idempotent, pairs with a verdict are skipped, a pending candidate falling below the floor is removed.
7. **Done.** **`GET /duplicates?state=`** — candidates with both names, score, tier, evidence. *Check:* in Scalar; returns a known pair; the state filter holds.
8. **Done.** **`POST /duplicates/sweep`** — enqueues `DetectDuplicates` for every title. *Check:* returns the count enqueued, that many jobs succeed, a second call while they are pending enqueues none.

### Phase 6–7 plan — review in Telegram

**Candidates.** `/duplicates [text]` sends one message describing one pending pair — both titles, ordered alphabetically and numbered 1 and 2, the tier and score, the evidence lines. Buttons: `Merge 1 ← 2`, `Merge 1 → 2` (the arrow points at the survivor); `Not a duplicate`; `First title details`, `Second title details`; and `|<`, `<`, `i/n`, `>`, `>|` to step through the list. The optional text narrows the list to pairs where either title matches it, as `/search` matches. Title details offers `Review duplicate candidates (n)`, the same message narrowed to that title, when n > 0.

**Verdicts.** Title details offers `Not-duplicate verdicts (n)` when n > 0: the same kind of message stepping through that title's verdicts, with the details buttons and one action, `Invalidate verdict`. There is deliberately no merge there. Invalidating deletes the verdict and queues detection for both titles, so the pair is proposed again by the normal route if it still scores.

**After an action** the message reloads at the same position with the count updated; which pair now sits there does not matter. An action button carries the id of the pair (or verdict) it was drawn for, never just a position, so it acts on what the user is looking at — a pair already resolved elsewhere answers 404 and the message just reloads. An empty list says so and drops its buttons.

**Button data.** Action buttons carry an item id, the position and the list's filter (a title id or the search text); a merge button names the survivor by its side of the pair as Core stores it (`a`/`b`), not by a second id. Ids in these buttons are written in a 22-character form instead of 32 hex characters, which keeps them inside Telegram's 64 bytes; only a long search text spills into `CallbackDataCache`.

1. **Done.** Core: `GET /duplicates` filters by `titleId` and `query`; `POST /duplicates/{id}/merge` (reviewer picks the survivor) and `/not-duplicate`. Merge copies the loser's verdicts to the winner (see *Merge*).
2. **Done.** Core: `GET /duplicates/verdicts?titleId=` lists `NotDuplicate` verdicts whose titles both exist; `DELETE /duplicates/verdicts/{id}` invalidates one and queues detection for both titles. *Check:* integration tests.
3. **Done.** Bot: the short id form for button data (`ShortId`) — groundwork, every snapshot unchanged; the longest new payload fits in 64 bytes.
4. **Done.** Bot: `/duplicates [text]` with navigation and the details buttons, read-only. *Check:* fixtures for first, middle, last and empty.
5. **Done.** Bot: the two merge buttons and `Not a duplicate`, reloading in place. *Check:* fixtures per action, acting on the last pair, emptying the list.
6. **Done.** Bot: the two counted buttons in title details. *Check:* details snapshots change only by those rows.
7. **Done.** Bot: the verdict list with `Invalidate verdict`. *Check:* fixtures for invalidating and emptying.

### Entities

- `RawChannelPost` — `ChannelName`, `Text`, `Link`, `MessageId`, `ReceivedAt`. Never written; superseded by `TitleSource.PostText`
- `TitleSource` — gains `Names`, `ParsedSeason`, `Year`, `PostText`, and a collection of `RawChannelPost`
- `Title` — keeps `Name` and `AlternativeNames` (new semantics); gains external IDs with `ResolutionState`, `ResolutionCandidates`, `AiringSeason`, `AiringYear`, `SequelDepth`; `Tags` stays user-curated
- `TitleMatchCandidate` — ordered pair, score, evidence, state
- `TitleMatchVerdict` — ordered pair, verdict, score at decision
- `TitleMergeRecord` — winner, loser, pre-merge snapshot
- `Notification` — kind, payload, created-at, delivered flag
- `BackgroundJob` — kind, target id, state, attempts

---

## Evaluation

The parser eval set proved its worth; the same discipline applies. Before tuning any weight, label real title pairs as duplicate / not-duplicate. Each record needs only `Names`, `Year`, `ParsedSeason` for both sides plus the verdict.

`Year` is an `int?` throughout the domain. It is a nullable *string* only in the model's wire schema, where a string stops the model inventing `0` for an absent year; `ParsedReleaseValidator` converts and range-checks it on the way out.

Ten real pairs beat fifty invented ones. The valuable ones are the near-misses that required thought, not the obvious matches.

The labelled set lives in `MediaTrackerCore.Tests/Data/`: titles exported by `tools/export_core_titles.py`, and a pairs file labelling two of them — or two sources of one title, standing alone as they did before the ingest check joined them — as duplicate or not. `DuplicateScorerTests` requires every duplicate to reach `Probable` (review) and everything else to stay below it.

First run, 2026-10-01 (13 pairs): duplicates score 60 (two titles of one season) and 40 (three split sources — no resolution data, so the name alone; resolved, they would share a provisional id and score 85); non-duplicates score 0, except a resolved season 1 against an unresolved season 4 at 20, held down only by depth against the stated season.

---

## Deferred

- **Vector search.** `pgvector` in the existing Postgres over **synopsis** embeddings, not titles — short invented words embed into a crowded region and return confident nonsense, whereas two teams' plot descriptions of one series are genuinely similar across languages. Would require extracting synopsis during parsing. This is the only proposed mechanism that could catch `Пихкиця` / `Кішка-куряга`.
- **`pg_trgm` + GIN** for fuzzy lexical matching at scale.
- **LLM tiebreaker** on the `Probable` tier only — constrained to weighing supplied evidence, never generating justifications, never generating candidates. A natural operation #2 for `MediaTracker.Ai`.
- **Blocking keys** for candidate generation, when all-pairs becomes slow.
- **Bounded depth walks.** Scoring only asks whether depth equals the parsed season, never what the depth is, so a walk could stop after counting `parsedSeason + 1` TV entries. Sound, but low-yield: it only helps candidates *deeper* than the parsed season, and the stored depth becomes a lower bound — unusable for phase 4, which compares depths between two titles, so the winner would need a complete walk anyway.
- **Format detection in the parser.** `ParsedRelease` says nothing about whether a post is a series or a film, so `format` is scored from AniList's side only. TV, TV_SHORT and MOVIE are all treated as first-class; only SPECIAL and MUSIC are penalised.

## Open items

- **`ParsedSeason` conflates "season 1" with "not stated".** A release text that explicitly says season 1 is indistinguishable from one that says nothing, so the explicit statement is discarded. Making `Season` nullable through the parser, contracts and entity would separate them and let an explicit 1 score as a confirmed match. Ripples through `MediaTracker.Ai`, the eval set, `MediaTrackerContracts` and a migration.
- **Bare trailing digits are not read as seasons by the parser.** `Оші но ко 3` parses as season 1. A prompt rule is risky in general — `Steins;Gate 0` and `Mob Psycho 100` end in numbers that belong to the title — so this needs an eval case before a rule.
- **Reparse a source from its retained post.** A parse that drops a name — observed with `#Jidou_Hanbaiki_MVO`, where the romaji name reached `Names` on one attempt and not the next — leaves resolution with an impoverished corpus and no way to recover short of deleting and re-adding the title. `TitleSource.PostText` and `ReleaserName` hold everything `ParseAsync` needs, so this is an endpoint over data already stored. Note the reparse will not reproduce the original output: the model is non-deterministic and the prompt will have moved on.
- **A title with no candidates is indistinguishable from one never resolved.** `ResolutionState.NoMatch` with an empty candidate list is the correct outcome when the only name is Ukrainian — AniList holds none — but it looks identical to a job that failed silently. Worth surfacing in the approval UI as "searched, found nothing" versus "not yet attempted".
- **Manual override for external IDs.** Some franchises cannot be resolved by any rule: *Attack on Titan Final Season* is numbered "season 4" by release teams while its prequel chain gives 5, and its fourth special is "part 4". Entering an AniList id or URL by hand is the escape hatch.

- **ONA-first franchises resolve to the sequel.** *Neko to Ryuu* season 1 is an ONA, its announced season 2 a TV entry. The depth walk counts only TV entries, so season 1 gets no depth (and no first-season bonus) while season 2 counts itself as depth 1 and gets it; and the normalizer folds "…Season 2" to a trailing digit, so "The Cat and the Dragon" vs "The Cat and the Dragon Season 2" scores 95 %, near-exact. Season 2 won, 60 to 55. Candidate fixes: count ONA/TV_SHORT in the depth walk; do not treat a trailing season number as a one-character typo; penalise entries that are `NOT_YET_RELEASED` or start after the source's `OriginalDate` — a team cannot have finished releasing a season that has not aired. Case kept in `MediaTrackerCore.Tests/Data/titles-2026-10-01.json`.
- **Supporting evidence alone proposes unrelated pairs.** Season, year and tag agreement add weight even when names and ids say nothing, so two unrelated titles that share only a season land in `Weak`. Seen on the first sweep (2026-10-01): an unresolved season 3 whose post gave no romaji name was proposed against every other season-3 title at 20 — +10 depth against stated season, +10 both posts state season 3. Possible fix: let those signals count *for* a pair only when names match at least loosely or the AniList ids match, while still counting *against* it always. Left as is to see whether it causes real trouble; the case is in the 2026-10-01 export (vending machine S3 against Grand Blue S3).
- **Year should outweigh season.** A stated year is precise and does not trip on how a franchise's prequel chain is numbered, so it should count for more than `SequelDepth`/`ParsedSeason` — today they are ±10/−15 against ±10/−20. Retune with the labelled set. When the year becomes editable, an edit should queue both external-id resolution and detection.
- **Undoing a mistaken "not duplicate".** A `NotDuplicate` verdict is final by design: new sources or edits never re-open it. The one way back is a person saying the verdict was a mistake — review (phase 7) needs an action that deletes the verdict and re-runs detection for the pair.
- **Job re-entrancy.** Approval triggers recalculation; merge changes titles, which is also a reason to recalculate. Not believed to be a problem at current scale — revisit if odd behaviour appears. Likely fixes if so: dedupe pending `DetectDuplicates` per title on enqueue, and enqueue only for the merge winner.
- Cost of recalculation on ID approval — `ExternalIds:DetectDuplicatesOnApproval` until measured.
- Value of *N* for the notification threshold.
- Review workflow shape: one-at-a-time versus paginated list.
- Whether `Title` keeps a denormalized column of `AggregatedNames` for search indexing, or computes the union on read. Computed is fine at current scale but cannot be indexed.
