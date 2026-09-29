---
name: start-bot
description: Rebuild the Docker images and start the Telegram bot with Compose. Use when asked to start, restart, or rebuild the bot, or to see a code change running.
---

# Start the bot

```bash
since=$(date -u +%Y-%m-%dT%H:%M:%S)
docker compose up -d --build telegram_bot
timeout 60 bash -c "until docker compose logs --since '$since' telegram_bot 2>&1 | grep -q 'Application started'; do sleep 0.5; done" || echo "TIMED OUT"
docker compose logs --since "$since" telegram_bot | grep -iE "error|exception|Application started"
```

Report what the log says. A successful build does not mean a working bot — DI and
configuration failures only appear at startup.

`telegram_bot` pulls in `core`, `bot_db`, `core_db` and `arm-server` through `depends_on`,
so this one service brings up the whole stack. Core is only rebuilt when named:
`docker compose up -d --build core telegram_bot`.

## Why wait for the log rather than sleep

`compose up -d` returns when the container is started, about a second before the app is
ready. Polling for the line takes ~3s; a fixed sleep either wastes time or is too short
when migrations run against a cold database. `--since` matters: logs persist across
restarts, so an unscoped grep matches a previous run's line.

## Notes

- `--build` is the point. Without it Compose reuses the existing image and the change is
  not running, which looks identical from the outside.
- Rebuild cost: ~1.5s when nothing changed, ~25s when any file in the build context did.
  `.dockerignore` excludes the test project, docs and frontend, so editing a snapshot no
  longer triggers a 25s image rebuild.
- `.NET` strings are UTF-16, so `grep`/`strings` on the built DLL will not find literals.
- `CAPTURE=true docker compose up -d telegram_bot` records each handled update to
  `./captures` as a test fixture. Off by default; see `docs/project-overview.md`.
