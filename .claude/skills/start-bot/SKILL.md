---
name: start-bot
description: Rebuild the Docker images and start the Telegram bot with Compose. Use when asked to start, restart, or rebuild the bot, or to see a code change running.
---

# Start the bot

```bash
./start_bot.sh
```

It rebuilds Core and the bot, waits for the bot's `Application started` line, and prints the
startup lines plus any error; it exits non-zero with the bot's log tail if the bot never starts.
Report what the log says. A successful build does not mean a working bot — DI and
configuration failures only appear at startup.

`telegram_bot` pulls in `core`, `bot-db`, `core-db` and `arm-server` through `depends_on`,
so starting it brings up the whole stack; the script names `core` too so Core is rebuilt.

## How it decides the stack is up

`compose up -d` returns when containers start, before the apps are ready, so the script uses
`--wait`: it holds until every healthcheck passes — `core-db`, `bot-db`, `arm-server`, and Core's
`/health`, which also checks Core's database. The bot has no healthcheck (it serves no HTTP), so
its readiness is its `Application started` line, read from when Docker says the container last
started. Never use a `--since` timestamp of your own without a zone: Compose reads it as local
time, and on this machine (CEST) that opened the window two hours early and matched old lines.

## Notes

- `--build` is the point. Without it Compose reuses the existing image and the change is
  not running, which looks identical from the outside.
- Rebuild cost: ~1.5s when nothing changed, ~25s when any file in the build context did.
  `.dockerignore` excludes the test project, docs and frontend, so editing a snapshot no
  longer triggers a 25s image rebuild.
- `.NET` strings are UTF-16, so `grep`/`strings` on the built DLL will not find literals.
- `CAPTURE=true docker compose up -d telegram_bot` records each handled update to
  `./captures` as a test fixture. Off by default; see `docs/project-overview.md`.
