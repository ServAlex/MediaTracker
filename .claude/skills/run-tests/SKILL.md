---
name: run-tests
description: Run the bot's characterization suite and Core's tests and report the result. Use when asked to run tests, check they pass, or verify a change did not alter behaviour.
---

# Run the tests

```bash
./run_tests.sh 2>&1 | grep -E "^Failed!|^Passed!|error CS"
```

Extra arguments go to `dotnet test`, e.g. `./run_tests.sh --filter "FullyQualifiedName~Merge"`.

Three lines come back, one per project: `MediaTrackerTelegramBot.Tests` (characterization
snapshots), `MediaTrackerCore.Tests` (Core in-process against Postgres) and
`MediaTracker.Ai.Tests` (the parser's deterministic parts, no model). Report all three as they
come. The first two need Docker — each starts its own Postgres.

## When a snapshot fails

These are characterization tests: they record what the handler does today, so a failure
means behaviour moved, not that something is necessarily wrong.

Verify writes a `.received.txt` beside each failing baseline in
`MediaTrackerTelegramBot.Tests/Snapshots/`. List them:

```bash
ls MediaTrackerTelegramBot.Tests/Snapshots/*.received.txt | sed 's/.*fixture=//;s/.json.received.txt//'
```

Read every diff before deciding anything:

```bash
cd MediaTrackerTelegramBot.Tests/Snapshots && diff <(cat NAME.verified.txt) <(cat NAME.received.txt)
```

Accept only once each diff is understood and wanted:

```bash
cd MediaTrackerTelegramBot.Tests/Snapshots && for f in *.received.txt; do mv "$f" "${f%.received.txt}.verified.txt"; done
```

Then run twice more. A suite that passes only sometimes is hiding something
non-deterministic, and that has happened here before.

## Unrecorded Core call

`unrecorded Core call: GET /titles/...` means the handler now asks Core something the
fixture never recorded. Add the call and its response to that fixture's `coreCalls`;
the error names the exact route.
