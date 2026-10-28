#!/bin/bash
# Rebuilds Core and the bot and starts them; Compose brings up the databases and arm-server too.
# --wait holds until every healthcheck passes. The bot has none — it serves no HTTP — so its
# readiness is its "Application started" line; then the startup lines and any error-level log
# lines (fail:, crit:) or exceptions are printed,
# since DI and configuration failures only show at startup, not at build.
set -e
cd "$(dirname "$0")"

# The commit /system reports, marked when the tree has changes not committed.
export COMMIT="$(git rev-parse --short HEAD)$(git diff --quiet HEAD || echo -dirty)"

docker compose up -d --build --wait core telegram_bot

# Logs are read from when each container last started, as Docker records it. A timestamp of our
# own would need its zone spelled out — without one, --since reads it as local time — and would
# miss a container Compose left running because nothing about it changed.
started() { docker inspect -f '{{.State.StartedAt}}' "$(docker compose ps -q "$1")"; }
bot_started=$(started telegram_bot)

if ! timeout 90 bash -c "until docker compose logs --since '$bot_started' telegram_bot 2>&1 | grep -q 'Application started'; do sleep 0.5; done"; then
	echo "The bot did not report starting within 90 s. Its log:"
	docker compose logs --since "$bot_started" telegram_bot | tail -40
	exit 1
fi

{
	docker compose logs --since "$(started core)" core
	docker compose logs --since "$bot_started" telegram_bot
} | grep -E "fail:|crit:|[Ee]xception|Application started"
