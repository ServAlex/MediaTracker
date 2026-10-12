---
name: inspect-code
description: Run ReSharper's inspections over the whole solution and summarize what they find. Use when asked to check for warnings, code smells, redundant code, or what ReSharper/Rider would flag — a build alone does not show those.
---

# Inspect the code

```bash
dnx -y JetBrains.ReSharper.GlobalTools -- inspectcode MediaTracker.slnx \
  --output=/tmp/mediatracker-inspect.sarif --format=Sarif --severity=SUGGESTION --no-build >/dev/null 2>&1
python3 .claude/skills/inspect-code/summarize.py /tmp/mediatracker-inspect.sarif
```

`dnx` runs ReSharper's command-line tools without installing them; the first run downloads the
package. `--no-build` inspects what was last built, so build first when the code changed. It takes
one to two minutes. The settings come from `.editorconfig`, the same ones the IDE uses.

The summary lists what is worth reading, then counts the usual false positives: handlers registered
by reflection, EF entities and JSON or config models look unused to a static inspector. Read those
only when looking for dead code, and check each one before removing it.

## Known and kept

- `CS8602` in `ReleaseSource.Name`: the `?.` chain short-circuits; the compiler does not warn.
- "always true/false according to nullable annotations" in `MediaTracker.Ai`: they guard what the
  model and HTTP pipeline return at runtime, which annotations do not promise.
- `MethodSupportsCancellation` in `UpdateLanesTests`: test waits bounded by a timeout already.

## A normal build

ReSharper's own inspections never appear in `dotnet build`. Compiler and analyzer warnings do, but
only for projects the build actually compiles — `dotnet build MediaTracker.slnx --no-incremental`
shows them all.
