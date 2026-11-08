# Assistant memory

A copy, kept in the repo, of what the coding assistant (Claude Code) remembers about this project
and how to work on it, so it is not lost with one machine. Copied 2026-10-12.

Its open items — deferred fixes, ideas to evaluate — moved to `todo.md`. This holds the rest:
agreements about how to work, and history worth knowing.

---

## Where open work and this copy live

*Reference, 2026-10-12.*

Open items go into `todo.md`, not into the assistant's memory, and are deleted there once done.
When the assistant writes or changes a memory, it updates this file to match — the user works from
more than one computer, and memory stays on one.

## Working agreement: commit and rebuild after a feature

*Feedback, 2026-10-04.*

When a feature is complete and the tests pass, commit it without asking. If it can be tried in the
Telegram bot, also run the `start-bot` skill so the running bot has it, and say whether the restart
came up clean.

**Why:** finished work is expected committed, and new features are tried right away in the live
bot. When a commit is not wanted, it is said explicitly ("don't commit yet").

**How to apply:** the last steps of a finished change are tests pass → commit → `start-bot` for
user-facing bot changes. Skip the commit only when told to.

This covers work that was asked for. When the request was only to investigate or check something and
a fix turns up, ask before changing code and committing it.

## Working agreement: amend follow-up rework

*Feedback, 2026-10-27.*

When a change just committed is revised in the same piece of work (e.g. simplified after review),
amend it into that commit rather than adding a second one, as long as it is not pushed.

**Why:** history should show the final change, not the iterations on it.

## History: the characterization test net for the Telegram handler

*Project, agreed 2026-09-24; the refactor it guarded is done.*

Before refactoring the then 650-line `TelegramWorkerUpdateHandler`, its behaviour was pinned with
characterization tests — snapshots of what it did, quirks included, not of what it should do — going
through the single public entry point `HandleUpdateAsync` only, since the private methods were what
the refactor moved.

Fixtures come from a capture rig rather than by hand, so the manual work is driving the bot in
Telegram. `MediaTrackerTelegramBot/Infrastructure/Capture/` records the `Update`, the Core
exchanges, the `IReleaseParser` answers and the outbound Telegram calls, plus bot DB rows either
side, as one JSON file per update. On with `Capture:Enabled` / `CAPTURE=true`; registers nothing
when off. `tools/scrub_captures.py` remaps real ids before anything is committed. (The harness
itself is described in `project-overview.md` under **Testing**.)

It worked without touching the handler first because `ITelegramBotClient` is a parameter of
`HandleUpdateAsync` and funnels everything through one `SendRequest`, and the handler's service
locator let a test swap dependencies.

**Why it mattered:** the handler had deliberate-looking quirks a refactor would silently "fix" —
`/start` falling through the `else if` chain, an unreachable reply-to-rename branch,
`HandleRestAsync` throwing on unknown update types, a dead `"Cancel"` callback branch whose button
was commented out. Recording behaviour first made each a visible, separate decision.

**Still applies:** snapshots must be scrubbed of `Guid.NewGuid()` and `DateTime.UtcNow`, which
`ReplyDataCodec` uses when a payload overflows 64 bytes into `CallbackDataCache` (the `r:` form). A
snapshot diff during a structural change means the change is wrong unless consciously accepted.

## The frontend is left to the user

*User, 2026-10-12.*

Disregard `frontend/`: the user will rewrite it themselves, later, to learn React. Don't change it,
don't keep Core endpoints alive or shaped for it, and don't add to-dos about it.

**How to apply:** when a Core change affects what the frontend calls, decide for the bot alone and
don't mention the frontend. Leave the rewrite to the user unless they ask for help with it.

## Release and deploy

*Project, 2026-10-26.*

A release tags the commit with its date (e.g. `2026.10.26`), builds images with that same tag and
pushes them to `registry.obelisk`. The cluster is k3s with Flux; its configuration lives in a
separate cluster-configs repo. This project's manifests are in `deploy/` (kustomize), the deployments naming their
images only as `core-image` and `bot-image`, which `images:` in `deploy/kustomization.yaml` maps to the registry
image and the release tag;
`build_and_push.sh [tag]` builds and pushes both, today's date by default.

**How to apply:** a release sets both `newTag` in `deploy/kustomization.yaml`. The namespace and
the secret `media-tracker` (telegram-token, openrouter-key; SOPS) live in cluster-configs, never here.

Live on the cluster since 2026-10-26. In cluster-configs, `clusters/home/flux/media-tracker.yaml` holds a
GitRepository on `https://gitea.obelisk/alex/MediaTracker`, branch `master` (not `main`), trusting the
self-signed `Obelisk-Root-CA` through the secret `obelisk-ca` (generated by a script from
`~/.config/kube-certificate/rootCA3.pem`, then SOPS), and a Kustomization on `./deploy` that depends on the
one applying `secrets/`. Flux deploys only what is pushed to Gitea's `master`.
`deploy.sh <tag>` tags HEAD, pushes the branch and the tag, starts Docker and runs `build_and_push.sh` with that tag.
It is run on the user's other machine, the one with the Gitea remote; the clone at `~/projects/MediaTracker-56fe4a` has no
remote, so pushes from it fail by design.
Development runs its own bot, @media_tracker_bot, with its own token, so `start-bot` never
competes with production for Telegram updates.
