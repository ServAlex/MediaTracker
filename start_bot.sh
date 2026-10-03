#!/bin/bash
# Rebuilds Core and the bot and starts them; Compose brings up the databases and arm-server too.
# Waits for the bot to report it has started, then prints the startup lines and any errors —
# DI and configuration failures only show at startup, not at build.
set -e
cd "$(dirname "$0")"

since=$(date -u +%Y-%m-%dT%H:%M:%S)
docker compose up -d --build core telegram_bot

if ! timeout 90 bash -c "until docker compose logs --since '$since' telegram_bot 2>&1 | grep -q 'Application started'; do sleep 0.5; done"; then
	echo "The bot did not report starting within 90 s. Its log:"
	docker compose logs --since "$since" telegram_bot | tail -40
	exit 1
fi

docker compose logs --since "$since" core telegram_bot | grep -iE "error|exception|Application started"
