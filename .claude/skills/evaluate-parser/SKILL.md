---
name: evaluate-parser
description: Score release parsing against labelled posts with a real model. Use when changing or choosing the model, the prompt (MediaTracker.Ai/Prompts/ReleaseParsing.md), the response schema or the validator, or when asked how well parsing works.
---

# Evaluate release parsing

```bash
dotnet run --project MediaTracker.Ai.Eval -v q -- [--rounds N] [--case ID] [model ...] 2>&1 | tail -40
```

No model given runs the bot's `Ai:Model`. Each model runs alone, without fallbacks, through the real
prompt, schema and validator. 40 cases take about 2½ minutes a model and a round; run it in the
background when that is too long to wait for.

- **A prompt, schema or validator change:** run before and after on the current model, and compare
  the misses, not only the counts. A rule for one kind of post can break others — a part rule once
  made the model see parts in plain `(Сезон 3)` posts.
- **A model choice:** several models in one run, `--rounds 3` to see which answer differently from
  run to run. Latency counts as much as accuracy: the bot waits on every forward.
- **One case:** `--case 24`.

Report every miss with its case's note, and say whether the change moved it.

The cases are in `MediaTracker.Ai.Eval/Cases/release-parsing.json`, labelled with the parse each
post should give. A new kind of post worth keeping goes there with its expected parse and a note,
from a capture scrubbed with `tools/scrub_captures.py`. These are not tests: `run_tests.sh` never
runs them.
