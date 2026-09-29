---
name: stop-bot
description: Stop the Telegram bot and the rest of the Compose stack. Use when asked to stop, shut down, or halt the bot.
---

# Stop the bot

```bash
docker compose stop
```

Stops every service: bot, Core, both databases and arm-server. Containers and volumes
survive, so `docker compose up -d` returns to the same state.

To leave Core and the databases running:

```bash
docker compose stop telegram_bot
```

`docker compose down` removes the containers as well. The databases live in `./dbdata`
and survive that too.
