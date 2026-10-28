
There is some documentation for the project in docs/ directory.
Open work — to do, to evaluate, to check — is in `docs/todo.md`; new items go there. `docs/assistant-memory.md`
is a copy of the assistant's memory about this project: keep it in step when that memory changes.

Be concise.

Comments should not be too long and should not describe the code, code is the documentation by itself.

Projects should follow vertical slices architecture.

Skills for the common tasks live in `.claude/skills/`: `start-bot` (rebuild images and run),
`stop-bot`, `run-tests` (including what to do with a changed snapshot), `inspect-code` (ReSharper's
inspections over the solution), `evaluate-parser` (release parsing scored against labelled posts
with a real model).

`.githooks/pre-commit` formats the staged C# files before each commit. Git uses it once a clone has
run `git config core.hooksPath .githooks`.
