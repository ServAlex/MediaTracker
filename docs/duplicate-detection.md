# Duplicate Detection & External IDs — Decisions

Companion to `project-overview.md` and `ai-decisions.md`. Covers external-ID enrichment, duplicate detection, and merging.

## Purpose

The same series arrives from several release teams under names that may share no characters. `Пихкиця` and `Кішка-куряга` are two Ukrainian fan translations of one show. Detection must therefore rest on evidence other than string similarity, and because no evidence is conclusive, every merge is **proposed** and manually approved.

Detection runs in the background whenever what a title matches on changes (see *Background jobs*), and on demand over the whole database (`POST /duplicates/sweep`). Both queue the same job; there is no separate batch implementation.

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

Where arm-server has no MAL id, the one AniList gives the entry (`idMal`) is kept. Fribb's lists miss some entries AniList links to MAL — *Joleobban* (2016), a Korean film, had none — and a MAL link also opens where AniList hides an adult entry from a visitor who is not logged in, showing 404. *(2026-10-28)*

**Risk to monitor:** `manami-project/anime-offline-database`, a major upstream input to Fribb's lists, reportedly stopped updating around July 2026. Fribb's repository still showed recent activity as of August 2026. Verify both are current before depending on them; self-hosting arm-server means a degraded upstream fails gradually rather than suddenly.

### Resolution state

**Decision: resolution is provisional by default.**

The top-scoring AniList candidate is written immediately with `ResolutionState = Provisional`; the full candidate set is retained. **A tie for first is no match:** the pick would be whichever AniList listed first, so the title is left at `NoMatch` with its candidates (`ExternalIdsDto.Tied`), and "Set External ID" offers them as buttons. *Date A Bullet*'s two films both scored 50 as the main title `Date A Bullet:`; before the season markers, seasons of one show tied the same way. An unresolved title contributes nothing to detection, whereas a wrong-but-flagged ID is visible and recoverable.

`ResolutionState` is **load-bearing evidence**, not metadata. A shared provisional id is strong evidence that still goes to review — otherwise two titles resolved to the same wrong entry would merge silently, which is the one failure that is expensive to undo.

**Decision: an AniList id may be held by any number of titles provisionally, but approved by only one.** The partial unique index covers `AniListId` only where `State = 'Approved'`. The resolver therefore always writes its winner, even when another title already holds that id, so both titles show the entry and detection sees the shared id as evidence.

**Approving an id that another title already has approved merges into that title.** Two approved holders of one id are by definition the same title — one AniList entry is one title here, per season like the entries themselves — so the approval is the confirmation, and the index guarantees the state never persists unmerged. The title approved first wins; the approve response says which title survived. A concurrent approval that loses the race on the index is retried as a merge, not surfaced as an error.

**An id can be set by hand** (`POST /titles/{id}/external-id`, the bot's "Set External ID") — an AniList, MAL or AniDB id, the latter two mapped to AniList through arm-server — while the title's id is not approved — for franchises no rule resolves, or a wrong guess. The chosen entry is applied exactly as the resolver applies its own winner, then approved: a typed id is a checked one, and approving it follows the merge rule above. Applying any entry clears the MAL and AniDB ids first, so a previous entry's never survive a cross-mapping that finds nothing.

**A title can be added from a link** (`POST /titles/from-external-id`, the bot's `/add`): an AniList, MAL or AniDB id, the latter two mapped to AniList through arm-server. A title already holding that entry approved is the answer and nothing is added. Otherwise a new title is named after the entry (English, else romaji), applied as above and approved — approval still merges into a holder approved in the meantime, so the unique index is never hit. A title holding the entry only provisionally does not stop the add: its guess may be wrong, and if it is right, detection pairs the two on the shared id. The new title has no sources, so its season shows as unspecified until a post joins it. `/add` with a name rather than a link searches AniList (`GET /anilist/search`): one entry found is added at once; several are offered as a button per entry, `#. year. format. name`, marked `(tracked)` when a title has it approved, and a reply with a link adds that entry while a reply with another name searches again. Any link can then be a title's source — details' `Add source ...`: nothing is read from it, the site names it (`www.` dropped), and a Telegram post keeps its channel as a forward would, so a later forward from there moves the source on.

**Title details say how the lookup went** where the ids alone do not: `NoMatch` with nothing found (correct for a Ukrainian-only title — AniList holds no Ukrainian names) reads differently from `NoMatch` over candidates too weak to write, which gives their count and the best score; `Unresolved` reads as not looked up yet, unless the latest resolution job is queued, running, retrying or failed, which is shown with its error. `GET /titles/{id}` carries this as `ExternalIdsDto.Candidates`, `BestScore` and `Lookup`; `Lookup` is the latest resolution job unless it succeeded, so a failure a later run made good is not shown.

Approving a provisional ID re-enqueues duplicate detection for that title. Behind `ExternalIds:DetectDuplicatesOnApproval` (on by default), until the cost is measured in practice.

---

## The three seasons

Three unrelated quantities were previously all called "season". They are separate fields:

| Field | Source | Used for |
|---|---|---|
| `AiringSeason` + `AiringYear` | AniList `season` / `seasonYear` | Display — "Spring 2026" |
| `SequelDepth` | Position in the AniList prequel chain | Matching only |
| `ParsedSeason` | The release text, via `IReleaseParser` | Matching; the `s2` in the display name |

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

**But "unspecified" is not "no evidence".** Release teams rarely write "season 1", so silence usually *does* mean a first season. Scoring nothing at all systematically disadvantaged first seasons: a season-3 candidate could claim a confirmed-match bonus while the correct first-season entry earned nothing from evidence that was equally available. Silence therefore scores a modest positive against `SequelDepth == 1`, and a mild negative against a deeper entry — mild because silence can also mean the parser missed a marker it should have caught (`Оші но ко 3` yielded 1 until 2026-10-27, when the prompt learned that a bare number after the title is the season).

**The season an entry states comes before its depth.** A sequel's titles and synonyms usually say which season it is — `…3rd Season`, `Versatile Mage Season 7`, `全职法师 第7季`, `転生したら剣でした 第2期`. Resolution reads only explicit markers (`Season N`, `Nth Season`, `第N期`, `第N季`, Chinese numerals included), never a bare trailing number (`Mob Psycho 100`) or `Final Season Part 2`, and none when an entry's names disagree. A stated season is scored exactly as a depth would be and replaces it; the depth walk decides only for entries that state none. It matters for chains of ONAs, where the walk, counting TV entries, finds no position at all: *Quanzhi Fashi* season 7 and *Tensei Shitara Ken Deshita* season 2 tied their own first seasons on name alone, and the tie went to whichever AniList listed first.

**The post's date stands in for a year no post states.** A stated year scores ±20 as before; without one, the earliest post's year is weak evidence. An entry that aired that year or the year before gains 10 — *Jidou Hanbaiki* season 3, aired 2026 and posted 2026, reached the floor by it. One that airs two or more years after the post loses 20, since a show that has not aired cannot have been dubbed. An earlier airing counts for nothing either way: dubs of old shows are common.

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

Five fields, each with one job:

| Field | Stored? | Contents |
|---|---|---|
| `Title.Name` | yes | The name, no season or year. Seeded at creation from the first source name; user-editable |
| `Title.AlternativeNames` | yes | Names people gave: entered by hand, or every merged-away title's names |
| `Title.ExternalNames` | yes | Romaji and English names of the AniList entry currently matched |
| `TitleSource.Names` | yes | Priority-ordered names as parsed from that source's post |
| `AggregatedNames` | **no — computed** | Union of the three lists above. The matching corpus and the display list |
| `Title.Tags` | yes | **User-curated.** Franchise grouping. Never derived |

**Machine writers never touch `AlternativeNames`; `ExternalNames` belongs to the current match.** Resolution replaces `ExternalNames` whenever the match changes and clears it, with the ids, airing season, year, start date and sequel depth, when a re-resolve finds nothing. A wrong match therefore leaves nothing behind. They were once one append-only list, and a wrong match's names stayed forever, feeding matching.

Re-resolution searches with `Name`, `AlternativeNames` and the sources' names, never `ExternalNames`: those came from the previous match, and searching with them would only find it again, wrong or not. Duplicate detection does use them.

`AggregatedNames` is a `[NotMapped]` property on the `Title` entity, so the resolver's search corpus and `TitleDto` (mapped by name) share one definition. It is only complete when `Sources` is loaded unfiltered. If the user never edits `Name`, that name also appears in the union via its source — accepted, not worth de-duplicating.

**`Title.Tags` stays curated.** They are user-authored franchise grouping; recomputing them from sources would wipe that on every import. A title starts with none — registering a forward does not copy the post's tags, which stay on its source — and title details leaves the section out while it is empty. Title details' `Add tag ...` adds one: a forced-reply prompt, answered by typing a tag or by picking one that `@bot text` suggests (inline mode, which must be on in BotFather). Tags are stored as hashtags, `#vending_machine`. Title details' `Extras` lists each source's post and ends with `Search:` over a button per tag — Telegram's own hashtag tap searches the chat's history instead, which is not wanted here; a tag too long for the button is shortened to its head and tail, 3:1. Under the tags, `Remove tag ...` posts a message with `Remove #tag` per tag and `Close`: it stays for the next removal, redrawn after each so its buttons are the tags left, and only `Close` deletes it. Each removal redraws the details `Extras` was opened from, noting only the latest one. Source tags remain on `TitleSource.Tags` — Core's title search already queries both separately.

### Display name

`TitleDto.DisplayName` is composed by Core on every read: `"{Name}, s{season} {year}"` — `"Пихкиця, s2 2026"`. The season is the highest `ParsedSeason` across sources, left out when it is 1 (unspecified); the year is `AiringYear`, else the earliest source `Year`, left out when unknown. No stored name carries a season or year, so the year AniList supplies after creation shows up without rewriting anything, and renaming edits only the bare name.

---

## Raw post retention

**Decision: the original post text is stored on the source itself, as `TitleSource.PostText`.**

`ParseAsync` takes the channel name and the text. The channel name is already `TitleSource.ReleaserName`, as are the link, channel id and dates, so the text is the only part of the parser's input that was not kept. Storing it once, on the source, avoids a second copy of fields the source already holds.

A source keeps **the text of its first post** only. Forwarding a later episode from the same channel — how the next one to watch is recorded — moves the source's link and date to it but keeps the first post's text, names, season, year and tags: those are what was parsed and matched on, and an episode post adds nothing to them.

**Reprocessing does not reproduce the prior parse.** The LLM is non-deterministic and the model and prompt will have changed. The raw record supports human recovery and re-deriving something reasonable; `TitleSource.Names` stays materialized as the record of what was actually decided.

**A source is reparsed by hand** from title details' `Extras` → `Reparse source ...`: a message listing the sources with their names and a button each. The press parses that source's kept post again with its releaser name as the channel, stores the names, season, year and tags it gives through `POST /title-sources/{id}/parsed` — which queues what matching needs, as other edits to matching input do — and turns the message into a record of what changed, redrawing the details. A source with no post kept, or a parse that finds no names, is left as it was. It exists for a parse that dropped a name, as `#Jidou_Hanbaiki_MVO` once did.

Secondary benefit: every imported post becomes a candidate case for the parser eval set, which currently holds 16 hand-copied examples.

### What a bad merge costs

Sources survive a merge intact, each with its post text, so a wrongly merged title can be rebuilt by moving its sources back and re-deriving from them — no re-forwarding. What only the loser held — its `Status`, `Name`, curated `Tags`, external ids and their approval, and which sources were its — is in the `TitleMergeRecord` snapshot, beside one of the winner as it was before taking any of it. The record has no foreign key to either title, so it outlives a winner later merged on. A merge is undone from it — see *Undoing a merge*.

---

## Detection pipeline

```
candidate generation → scoring → evidence + score + tier → review → merge
```

### Retrieval

AniList's own search tolerates fuzziness poorly on long strings — `Futsutsuka na Akujo dewa Gozaimasu ga: …` returns nothing because AniList writes `… de wa …`, and one space suppresses the whole entry. Resolution therefore retries with progressively shorter forms of the name: the full string, then the part before a colon or dash, then the first three words. Scoring still runs on the full name, so a loose query widens what gets considered without letting it produce a confident wrong answer. When the release states a season above 1, `<name> <season>` is searched first: `Jidou Hanbaiki 3`, `Quanzhi Fashi 7` and `Tensei shitara Ken deshita 2` each return the one right entry, where the bare names return three, eight and two. The bare name is still searched afterwards unless the first search already found a good enough match, so a team numbering seasons differently from AniList loses nothing. A name with Cyrillic letters is not searched at all: AniList holds no Ukrainian or Russian titles, so it only spent a query; it still takes part in scoring.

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
| One name the start of the other, covering ≥ 60 % / 35 % / 20 % of it | +22 / +16 / +13 |
| One name inside the other (not at the start), same coverage bands | +17 / +12 / +7 |
| `SequelDepth` equal (both known), unless both posts state the same season | +10 |
| `SequelDepth` differs (both known) | −20 |
| One side's `SequelDepth` equals the other's `ParsedSeason` > 1 (depths not both known), unless both posts state the same season | +8 |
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

Name similarity and containment are alternatives: the larger counts, never both. Containment is the resolver's truncation rule scaled to this table and, as there, kept below "close": a prefix matches every season of a show alike, so it lifts a pair into view and leaves telling seasons apart to other evidence. It exists for teams that translate a title more or less fully — `Перекур за супермаркетом` against `Перекур за супермаркетом з тобою`, seen 2026-10-02, where the shorter post gave no romaji name, never resolved, and scored 12 on edit similarity alone.

**A season agreement counts once.** Two posts stating the same season earn +10, and a depth agreeing with them adds nothing more — counted twice, every two posts of one season reached Weak and surfaced as a pair, on season alone. Depth against a stated season is +8, below two posts agreeing, since a depth is the resolver's reading of AniList. Disagreements still count each.

The depth-against-stated-season rows are the resolver's comparison applied between titles. Without them a resolved season 1 and an unresolved season 4 of the same show share an exact name and nothing else, and land in review. `DuplicateScorer` implements the table; the score is clamped to 0–100.

Detection never produces `Certain`: two approved matching ids cannot coexist, because approving the second one merges it (see *Resolution state*). The tier is that merge, made at approval time.

**No signal is a veto.** ID conflict in particular is a penalty, not an exclusion: with fuzzy resolution a wrong ID on either side would otherwise permanently block a correct merge, invisibly.

### Verdict store

`TitleMatchVerdict(TitleAId, TitleBId, Verdict, ScoreAtDecision, DecidedAt)`, ordered by ID so `(A,B)` and `(B,A)` cannot both exist.

`NotDuplicate` is **final**: new sources and edits never re-open the pair, or every sweep would re-surface every rejected pair and the queue would become noise. The one way back is a person invalidating the verdict as a mistake, which deletes it and re-runs detection for both titles.

### Merge

Sources stay separate and relink to the surviving title:

0. **Demote the loser's primary source** (`IsPrimary = false`) no later than relinking. `TitleSources` carries `UNIQUE (TitleId) WHERE IsPrimary = true`, so repointing a second primary at the winner violates it. Postgres unique indexes are not deferrable, so this cannot be fixed up later in the same transaction. `TitleMerger` does 0 and 1 in **one `UPDATE`**: each row leaves the partial index as it moves.
1. Loser's `TitleSource` rows repoint to the winner (`TitleId`).
2. Winner's `AlternativeNames` gains the loser's `AlternativeNames` and the loser's `Name`, de-duplicated case-insensitively. Whether `Name` was edited is not tracked and does not need to be: an unedited one is a source name the winner now has anyway. The loser's `ExternalNames` belong to its match and are not kept.
3. `Title.Tags` (curated) and `Title.ExternalLinks` are unioned.
4. `Status` — winner's, unless the winner is `NotDecided` and the loser is not. **External ids** — winner's, unless the loser's are `Approved` and the winner's are not: then the winner takes the loser's ids, approval, `ExternalNames`, airing season, year and start date, and sequel depth. A merge says the two are one title and an approval says someone checked the id, so a checked id survives whichever side it was on. Two different approved ids cannot both be right; the winner's stays, the loser's is in the snapshot.
5. `TitleMergeRecord` written with pre-merge snapshots of both sides: each one's own fields, external ids and approval, and which sources were its. `ScoreAtMerge` is null unless detection proposed the merge.
6. The loser's `NotDuplicate` verdicts are copied to the winner — "not a duplicate of X" said of the loser holds for the winner, since they are one title. Copied, not moved, so the original stays on record. Skipped when the pair already has a verdict, and when X is the winner itself: merging a pair once judged distinct overrules that verdict. Detection removes a pending candidate whose pair has since gained a verdict.
7. Loser deleted, last. If the winner takes the loser's approved id, the loser first gives up its approval, since only one title may hold an id approved; the snapshot still records it as approved.
8. `DetectDuplicates` enqueued for the winner — its names changed.

Entry points: approving an id another title already has approved (automatic, see *Resolution state*), the review buttons in the bot (`POST /duplicates/{id}/merge`), and `POST /titles/{id}/merge-into/{targetId}`.

The whole sequence runs in one transaction; step 8 runs after the commit, because the enqueue wakes the processor at once and the job must be visible to it. The winner keeps whichever source was already its primary.

Because `AggregatedNames` is computed from sources, most of the merge is just step 1.

**Merging improves future matching.** The surviving title now carries both fan translations, so later candidates matching either name will hit.

### Undoing a merge

`TitleMergeUndoer` takes the loser back out of the winner, in one transaction:

1. The loser is recreated **under its old id** with its own name, alternative names, status, tags and links. Its verdicts, which have no foreign key, apply again, and so do records of merges into it.
2. Its sources still on the winner go back, its primary again when that is among them, else the earliest. Sources it had that left since — split off, deleted — stay where they are. When the winner's main source was one of them, its old main source takes over again, else its earliest.
3. **External ids.** When the winner took the loser's approved id, it goes back, and the winner gets its own from its snapshot, or looks one up. Otherwise the loser gets its ids back, downgraded to Provisional if another title holds them approved since — unless they are the winner's: then they are what merged the two, as approving an id another title holds does, and are looked up afresh.
4. The winner gives back what the merge gave it: the loser's names, tags and links that its snapshot does not have, and `NotDecided` when it took the loser's status and still has it.
5. The copies of the loser's verdicts the merge made are deleted, matched by the other title and when and by whom they were decided, and the two are recorded as not duplicates.
6. The record is marked undone. Both titles' matching is queued again after the commit.

A record written before the winner's snapshot was kept (2026-10-28) is undone all the same, with a guess for step 4: what the winner's remaining sources also carry is kept, and its status is left alone. Only merges into a title that still exists are offered; a merge into a title since merged on is reached by undoing that later merge first. With none of its sources left on the winner, there is nothing to take out.

Entry points: `GET /titles/{id}/merges` lists what can be undone, `POST /merges/{id}/undo` undoes one; in the bot, title details' `Extras` → `Undo merge ...`.

---

## Notifications

`Notification` lives in `core-db` and is exposed via the API. What the user wants from notifications is not settled — they matter once there is a web frontend — so this is the minimum, to be refined:

- **Raised** by duplicate detection when a pending pair first reaches `Strong`: created at that score, or lifted to it by a re-run. A re-run that leaves it `Strong` raises nothing. Kind `DuplicatesDetected`; the payload carries the candidate id, both title ids and the score.
- **Dismissed** by `POST /notifications/{id}/dismiss`, which stamps `DismissedAt`. A dismissed notification is neither listed nor counted. Dismissing is the only state a notification has.
- **Not tied to the candidate.** A pair later merged or rejected leaves its notification until someone dismisses it.

Delivery to Telegram is not built (`DeliveredToTelegramAt` is unused); it and its planned threshold rule are in `todo.md`.

---

## Review in Telegram

Telegram first; web review comes later.

**Candidates.** `/duplicates [text]` sends one message describing one pending pair — both titles, ordered alphabetically and numbered 1 and 2, the tier and score, the evidence lines. Buttons: `Merge 1 ← 2`, `Merge 1 → 2` (the arrow points at the survivor); `Not a duplicate`; `Not a duplicate, add tag to both`, which records the same verdict and then asks for one tag for both titles — two seasons or spin-offs of one franchise; `First title details`, `Second title details`; and `|<`, `<`, `i/n`, `>`, `>|` to step through the list. The optional text narrows the list to pairs where either title matches it, as `/search` matches. Title details offers `Review duplicate candidates (n)`, the same message narrowed to that title, when n > 0.

**By hand.** A pair detection missed is merged from title details' `Extras` → `Find duplicate to absorb`: a forced-reply prompt answered only by a title picked with `@bot %name`, since that pick carries the title's id and a name alone may be several seasons'. A confirmation lists 1, the title asked about, and 2, the one picked, with `Merge 1 ← 2`, `Merge 1 → 2`, both details and `Cancel`; merging or cancelling rewrites it, so no merge button is left to press by mistake, and deletes the prompt. It calls `POST /titles/{id}/merge-into/{targetId}` directly — there is no candidate to resolve.

**Verdicts.** Title details offers `Not-duplicate verdicts (n)` when n > 0: the same kind of message stepping through that title's verdicts, with the details buttons and one action, `Invalidate verdict`. There is deliberately no merge there.

**After an action** the message reloads at the same position with the count updated; which pair now sits there does not matter. An action button carries the id of the pair (or verdict) it was drawn for, never just a position, so it acts on what the user is looking at — a pair already resolved elsewhere answers 404 and the message just reloads. An empty list says so and drops its buttons.

**Button data.** Action buttons carry an item id, the position and the list's filter (a title id or the search text); a merge button names the survivor by its side of the pair as Core stores it (`a`/`b`), not by a second id. Ids in these buttons are written in 22 characters (`ShortId`) instead of 32 hex, which keeps them inside Telegram's 64 bytes; only a long search text spills into `CallbackDataCache`.

---

## Background jobs

`BackgroundJob(Kind, TargetId, State, Attempts, NextAttemptAt, HeartbeatAt)` plus a `BackgroundService` poller. No Hangfire or Quartz — consistent with the solution-wide minimal-dependency preference.

Three mechanics worth stating, because they interlock:

- **Claiming** is a single `UPDATE ... WHERE Id = (SELECT ... FOR UPDATE SKIP LOCKED LIMIT 1) RETURNING *`. Atomic, and safe if Core ever runs more than one replica.
- **Enqueue dedupe** is the partial unique index on `(Kind, TargetId)` filtered to `Pending`/`Running`. A duplicate enqueue is an `INSERT … ON CONFLICT DO NOTHING` against that index rather than a read-then-write race; no exception, so nothing logs a failure for it. That settles the re-entrancy open item for the common case.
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
- Romaji folding: macrons (`ō` → `o`, `ū` → `u`), long vowels (`ou`/`oo` → `o`, `uu` → `u`), hyphens and honorific separators (`Kishi-sama` → `Kishi sama`), and `&` as `and` (`Off & Monster Season` → `Off and Monster Season`, which left *Monogatari* at a 91 % "close" match).

Aggressive folding is safe for romaji: false collisions between distinct series are rare.

**Season-augmented comparison.** Names are stored without a season, but AniList puts the season *in* the title — season two of *Clevatess* is "Clevatess Season 2" in English and "Clevatess II: …" in romaji. Comparing the bare name scores the **correct** entry lower than the wrong one, because season one matches exactly; the name signal then argues against the answer sequel depth argues for. Resolution therefore compares `"<name> <season>"` as an extra variant whenever `ParsedSeason > 1`, which normalizes to the same shape as AniList's own marker. Appended, never substituted: many sequel entries carry no season marker in any title field and still have to match the bare form.

**Name comparison is graded, not binary.** Levenshtein similarity over the compact normalized forms, taking the best pair across both name sets. Exact-or-nothing scoring loses most of the real signal — a release team's transliteration differing from AniList's by one character (`Tabidachi no Yoak` vs `Tabidachi no Yoake`) is the same title, and a containment check scores it barely above unrelated.

**Truncation is scored separately from spelling drift**, because edit distance cannot see it. Hashtags routinely shorten long titles — `#Jidou_Hanbaiki` stands for `Jidou Hanbaiki ni Umarekawatta Ore wa Meikyuu wo Samayou` — and a 12-character prefix against a 45-character title scores near zero on edit distance despite being unambiguous. When one normalized name contains the other, the fraction of the longer form covered is scored instead, with a prefix ranked above a mid-string match since truncation happens at the end. A minimum length of eight characters keeps short words from matching by coincidence.

**Two short forms score as near-exact, not as truncations.** A release's tags are picked to name the title, so a name spelled out by one of its own tags, of two words or more, that starts the entry's title scores 45 — `#Jidou_Hanbaiki_MVO` against `Jidou Hanbaiki ni Umarekawatta Ore wa Meikyuu wo Samayou 3rd Season` scored 18 as a 26 % prefix and left the right entry at 43, below the floor. So does a name equal to the entry's main title before a colon: `Romelia Senki` against `Romelia Senki: Maou wo Taoshita…` had no name match at all, and `Saikyou Degarashi Ouji no Anyaku Teii Arasoi` scored 22. One word stays a truncation — `Frieren` starts too many titles — and a prefix still matches every season alike, so telling them apart stays with the season evidence.

Containment is deliberately capped below the "close" similarity band: a prefix matches *every* season of a show equally, so it exists to lift the right candidates over the confidence floor and let season and year evidence discriminate between them. This matters most for Ukrainian-primary titles, where AniList holds no Ukrainian name at all and the romaji name — the one most likely to have been shortened into a tag — is the only one that can match.

---

## Phases

| Phase | Contents | Status |
|---|---|---|
| 0 | Entity groundwork — no behaviour | Done |
| 1 | Background job infrastructure | Done |
| 2 | AniList resolution + arm-server cross-mapping; external links and airing season | Done |
| 3 | Provisional-ID approval flow | Done |
| 4 | Core test project, merge, approval-merge, duplicate scoring, sweep | Done |
| 5 | Notifications | Started: raised for pairs reaching `Strong`; list, count and dismiss endpoints. Delivery to Telegram not built |
| 6–7 | Review in Telegram | Done |

---

## Evaluation

The parser eval set proved its worth; the same discipline applies. Before tuning any weight, label real title pairs as duplicate / not-duplicate.

Ten real pairs beat fifty invented ones. The valuable ones are the near-misses that required thought, not the obvious matches.

The labelled set lives in `MediaTrackerCore.Tests/Data/`: titles exported by `tools/export_core_titles.py`, and a pairs file labelling two of them — or two sources of one title, standing alone as they did before the ingest check joined them — as duplicate or not. `DuplicateScorerTests` requires every duplicate to reach `Probable` (review) and everything else to stay below it.

First run, 2026-10-01 (13 pairs): duplicates score 60 (two titles of one season) and 40 (three split sources — no resolution data, so the name alone; resolved, they would share a provisional id and score 85); non-duplicates score 0, except a resolved season 1 against an unresolved season 4 at 20, held down only by depth against the stated season.

---

## Deferred

Mechanisms for later — vector search, `pg_trgm`, an LLM tiebreaker, blocking keys, format detection — are in **`todo.md`** under *To evaluate*.

## Open items

In **`todo.md`**.
