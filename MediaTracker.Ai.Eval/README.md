# Release parsing evaluation

Runs labelled posts through the real `IReleaseParser` — prompt, schema, OpenRouter policies,
validator — and scores what comes back field by field. For deciding on a model, a prompt change or
a validator change; not a test, as it calls a model and costs free-tier requests.

```
dotnet run --project MediaTracker.Ai.Eval -- [--rounds N] [--case ID] [--cases PATH] [model ...]
```

- Models default to the bot's `Ai:Model`; each runs alone, without fallbacks.
- Settings and the key come from the bot's `appsettings.json` and `appsettings.Development.json`,
  or `Ai__ApiKey`.
- Calls are paced at the bot's `RequestsPerMinute` outside the module, so a call's time is the
  model's alone. 14 cases take under a minute a model and a round; the free limit is 1000 requests a day for
  the whole account, the bots included.
- `--cases PATH` runs another case file, such as the 40 of 2026-10-27 from git history.
- `--rounds 3` shows which cases a model answers differently from run to run.

The report: cases with every field right, each field's count, errors, the validator's repairs (output
quality overstates model quality by that much), latency, and each miss with its case's note. Names
are compared as matching sees them, case and punctuation aside. An errored or empty parse misses
every field.

## Cases

`Cases/release-parsing.json`: posts forwarded on 2026-09-24 and 2026-10-27, scrubbed of ids, each
labelled with the parse it should give. The labels are the bot's own parse, corrected by hand where
it was wrong; a `note` says what a case is there for. New captures (`CAPTURE=true`, then
`tools/scrub_captures.py`) are added the same way: channel, text and the expected parse.
