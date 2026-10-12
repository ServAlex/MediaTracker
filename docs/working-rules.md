# Working Rules

Companion to `project-overview.md`, `ai-decisions.md` and `duplicate-detection.md`. Those record *what*
was decided; this records *how* work on them is planned and considered done.

Applies to any multi-step plan in this solution.

---

## Plans

A plan is a numbered list of steps. Each step states what it changes and how it is checked.

### Every step has acceptance criteria

Their purpose is narrow: confirm the step was executed **completely** and at least **roughly correctly**,
before the next step is built on top of it. They are not a quality bar or a test suite.

They are checks, not descriptions of the work. "Entities written" is not a criterion. This is:

> Project builds. Migration generated and applied on container start. `GET /dev/migrations` lists it as
> applied. `GET /dev/db-info` responds.

Simple criteria are the common case and are fine. Rules:

- **Written before the step is executed.** Criteria written afterwards describe what happened, not what
  was required — and they always pass.
- **Observable.** Something to run, call, or look at: a build, a request, a query, a log line, an eval
  score.
- **Falsifiable.** If there is no realistic way for it to fail, it is not a criterion.
- **Scoped to the step.** Don't restate earlier steps' criteria, except for the no-degradation check below.

### No step leads to degradation

If the solution ran at step N−1, it runs at step N. Same for everything else that already worked:
migrations apply cleanly, the bot answers, the API serves, existing endpoints keep their shape.

Every step therefore carries one implicit criterion: **everything that worked before still works.**

Consequences for how steps are cut:

- **Schema changes go additive first.** Add column → populate → switch readers → drop the old one. Four
  steps, each ending in a runnable state.
- **New code may land unwired.** A class library, an entity, a job kind with no producer — all valid as a
  step, provided it builds and nothing calls it yet.
- **Never rename and rewire in one step.** If a rename breaks callers, the callers are now in the same
  step and that step has two independent ways to fail.
- **Destructive operations get their own step**, with the recovery path stated in the criteria.

If a step genuinely cannot preserve a running state — rare — say so explicitly and make the restoring step
the immediate next one. Nothing goes between them.

### Step size

One concern per step. If the description contains "and then", or the criteria need more than a few lines,
it is two steps.

A step should be revertable on its own. If reverting step 6 also requires reverting 5 and 4, the
boundaries were drawn in the wrong place.

### Ordering

Groundwork before behaviour — the `duplicate-detection.md` phase table already works this way
("Phase 0 — Entity groundwork, no behaviour"). Entities and infrastructure land inert; the behaviour that
uses them lands next, with criteria that actually exercise it.

---

## Usual criteria by step type

A starting point, not a template to paste unread.

| Step type | Usual criteria |
|---|---|
| Entities / migration | Builds; migration generated; applies on container start; listed in `/dev/migrations`; existing rows survive |
| API endpoint | Integration test in `MediaTrackerCore.Tests`: happy path returns the expected shape; the one interesting failure case returns the intended status; existing endpoints unchanged |
| Contracts change | Both `Core` and the bot build against the shared library; the Refit client still compiles |
| Bot handler | Reachable end-to-end in a real chat; callback data round-trips through `ReplyDataCodec`, including the overflow path |
| Background job | Enqueues; claimed exactly once; retries with backoff; parks as `Failed` after `MaxAttempts`; duplicate enqueue is rejected by the partial index |
| AI / prompt / model change | Eval harness runs the labelled set; score recorded and compared with the previous run; canary cases hold; repair-log volume noted |
| Refactor | Behaviour unchanged — same routes, same responses; the refactored path is exercised by an existing check |
| External integration | Runs against the real service once; the behaviour when it is unreachable is defined and observed |

---

## AI steps specifically

Non-deterministic output cannot be an acceptance criterion by itself. The criteria are about the harness,
not the answer:

- eval run completes and its report is kept
- per-field score against the labelled set, compared with the previous run
- canary cases still pass (**#4** single hashtag, **#8** Ukrainian name only in a tag, **#16** PascalCase in
  two scripts)
- deterministic stages (`TagExtractor`, `ParsedReleaseValidator`) checked the ordinary way

"Looked right when I tried it" is not a criterion.

---

## Documentation

A step that changes a recorded decision updates the relevant companion doc **within that step**. The docs
are the state of the design; a plan that lands behaviour and leaves a doc stale has not finished.

New unknowns surfaced by a step go into **`todo.md`**, not into the plan. Plans hold work that is
decided; `todo.md` holds what is not — to do, to evaluate, to check. When an item there is done, it
is deleted and its outcome recorded in the doc it concerns.

---

## Wording

- Steps are imperative and specific: "Add `ParsedSeason` to `TitleSource`", not "Source improvements".
- Criteria are checks a second person could run without asking what was meant.
- "Should work", "verify it's correct", and "make sure nothing broke" are not criteria.
