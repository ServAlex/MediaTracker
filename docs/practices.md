# Practices

Companion to `working-rules.md`. That file records how work is *planned*; this one records
how it is *done* — the rules the Telegram bot's refactor settled on, and the measurements
behind them so they are not re-argued from intuition.

The mechanics of the test harness live in `project-overview.md` under **Testing**. This file
is about the rules, not the plumbing.

---

## Behaviour and structure never move in the same commit

A commit either changes what the bot does or changes how the code is arranged, never both.
The test suite makes this checkable: a structural change must leave all snapshots untouched,
and a behavioural one must change exactly the snapshots it meant to.

When a refactor *forces* a behaviour change, the behaviour change goes first, alone, with its
snapshot diff reviewed. Turning the message handler's `if`/`else if` chain into a dispatcher
required `/start` to gain an `else`; that fix was its own commit before the dispatcher landed.

## Working with the snapshots

- **Read every diff before accepting it.** A diff is either a bug or an intended change, and
  the only way to tell is to look. Accepting in bulk without reading defeats the suite.
- **Run twice after accepting.** A suite that passes only sometimes is hiding something
  non-deterministic. Row ordering and a random `Guid` have both been caught this way.
- **Fixtures must not depend on wall-clock time.** Cache rows carrying real expiry dates
  quietly passed their expiry and turned working buttons into expired ones, with a wrong
  baseline committed. Scaffolding rows are dated `2099-01-01`; only the fixture that is
  *about* expiry carries a past date.
- **A failing replay is information.** `unrecorded Core call: GET /titles/...` names the exact
  route the handler now asks for, which is usually faster than reasoning about the change.

## Adding to the bot

A new command is one class deriving from `CommandHandler`. A new button is one `ReplyData`
variant, named by its `[ButtonTag]`, plus one class deriving from `CallbackHandler<T>`; the
variant goes in the `Buttons.cs` beside its handler. All are found by assembly scanning
(`AddMessaging`, `ReplyDataFormat`), so neither the dispatchers nor the registration change. `/help`
is read from the command handlers too: it lists every one in alphabetical order, with the
parameter hint passed to the base (`"name"`, `"[name]"`), unless it overrides `Listed`.

The `/` menu offers only the groups — `/list`, `/register`, `/admin` — and `/queue` last, because
Telegram Desktop shows four and a half rows before it scrolls. `/help` sits in `/admin`. A group is
a `CommandGroupHandler` naming its commands in the order it lists them, so a new listed command
also goes into one group, unless it is `Suggested` on the menu itself; `CommandGroupTests` fails
until it does. The menu is published at startup and on `/start`.

A test walks the variants `ReplyDataFormat` found and fails if one has no handler, or two share
a tag — exhaustiveness the old `switch` could only discover when someone pressed the button.

Message handler order only matters between handlers that could match the same message. The
command prefixes are mutually exclusive and share the default `Order`; a reply to a prompt
matches whatever its text, so `PromptReplyHandler` sits after them.

A prompt asking for a reply about a title is a `ReplyPrompt`: its first line opens with its own
words and carries the title id in a spoiler, and its handler derives from `PromptReplyHandler`.
The openings differ, so replies to different prompts can never be confused. Ids are `ShortId`s,
comma-separated when a prompt is about several titles (adding a tag to both of a duplicate pair);
a handler takes a prompt about several only when it says `AcceptsSeveral`, so rename and set
external id still answer one title. After a `|` the spoiler may say where the prompt was asked
from (`DetailsOrigin`): the details message, and its place in a title list.

`/add`'s entries to pick from are about no title yet, so they are not a `ReplyPrompt`: a reply to a
message opening `Add a title:` is `AddReplyHandler`'s, which has the same `Order`.

A prompt opens a forced reply, so the reply bar is already up; ✕ on it backs out. Not
`Selective`: that targets only users the prompt mentions or replies to, and a prompt does neither.

**What changes a title redraws the details it was started from.** Title details' buttons carry
their list position; the menu or prompt they open records the details message as a
`DetailsOrigin` — in its buttons' data (status, primary source) or its prompt's spoiler (rename,
tag, external id). The result redraws those details in place, at the same list position, so a
title that left the list gives way to the next; the menu becomes a record without buttons, and a
reply's answer quotes the redrawn details. Started elsewhere — the card's "Set status", the
duplicate review's tag for both — the answer carries a details button instead.

**A forced-reply prompt is cleaned up when its operation completes.** Adding one means deciding
where it is done and deleting it there (`MessageCleanup.TryDeleteAsync`, or `DeletePromptAsync` in a
`PromptReplyHandler`): on the reply that completes it, or — when the reply only leads to a further
choice, as finding a duplicate leads to a merge confirmation — on every way out of that choice,
which carries the prompt's message id. A reply that fails validation keeps the prompt, so it can be
answered again.

## Reflection: once at startup, never per call

Avoid reflection. Where it earns its place is removing a second place to edit — a table that
would otherwise be maintained by hand and drift — and then it runs once, at startup, not on
every call.

`ReplyDataFormat` is the example. Its static constructor finds every `ReplyData` variant in the
assembly, each named by its `[ButtonTag]`, and builds tag and reader tables from them — and the
type list the callback cache's JSON is written and read with — so adding a variant is adding a
record beside its handler, and the base never lists them. A variant with no tag or no `Parse`
throws while that table is built, rather than when someone presses the button. `TitleIdReplyData<TSelf>` does
the same for construction: C# has no constructor constraint with arguments, so the primary
constructor is compiled to a delegate once per closed type.

Neither the encode nor the decode path touches reflection. Each variant writes its own values
and reads its own remainder, which is also what lets the last value hold free text unescaped —
the split stops before it.

## Two invariants that the tests cannot defend

- **`ITelegramBotClient` travels in the context, never from DI.** Capture and the tests both
  work by substituting the client that arrives from the update loop. Resolving it from the
  container would leave both silently observing nothing — and still passing.
- **Every callback query gets answered.** Telegram spins the button until it is answered, so a
  handler that throws must not skip it: the failure is answered with an alert and then rethrown.
  A failure to answer is logged, not thrown, or it would replace whatever the handler was failing
  with.

## Callback payloads carry ids, not display text

Payloads hold ids and what the button is for — a target status, a list position and its filter,
the message it was opened from. Names, links and prior states are read at press time.

Two reasons, in order of importance. **Correctness:** a name baked into a button is a snapshot
from when the keyboard was drawn, so renaming a title left buttons reporting a move that never
happened. **Fit:** `callback_data` is 64 bytes and title names run 16–122 bytes (avg 55) — a name
never had room, so every such payload spilled to `CallbackDataCache` and expired after two days.
A button carrying more than its id writes ids as `ShortId`s (22 characters, not 32 hex), which
keeps everything but free text inline.

Changing a variant's shape breaks every button already sitting in chat history; they decode to
nothing and answer "button expired, regenerate". That is acceptable in development; before a
release, see `todo.md`.

## A handler refreshes only the messages it was handed

A press rewrites the message its own button sits on, and the details it was opened from when it
was given them explicitly (`DetailsOrigin`, carried by the menu's buttons or the prompt's
spoiler) — nothing else. Picking a status rewrites that menu and the details that opened it.
Cards, lists and other details elsewhere in the chat keep showing what they showed when they
were sent, and are left alone.

The alternative — hunting down every message that mentions a title — means tracking message
ids per title indefinitely, for a chat history the bot does not own.

## Null means the value does not exist

In the contracts, a list is never null — empty says "none" — and a single field is null only when
the value is absent or unknown: a source with no link, a title with no AniList match. Core's JSON
enforces it (`RespectNullableAnnotations`, `RespectRequiredConstructorParameters`): a request that
leaves out or nulls what its contract does not allow gets a 400 instead of reaching the database.

What made null mean something else was the full update: null for "leave it as it is". There are
none left. A change is an endpoint for one intent — rename, add a tag, point a source at a newer
post — which writes only its own columns, so a job writing another meanwhile keeps its write. A
whole object read and sent back overwrites what changed since it was read.

**What would break the rule:** a request that sends only some fields, such as a general edit form.
Then "not sent" has to differ from "cleared", and null cannot carry both. Give that request an
`Optional<T>` field (a JSON Merge Patch), not a nullable one, and revisit this section. A list in
such a request is still replaced whole, so lists keep their add/remove endpoints.

## Lists of names and tags are shown in Ukrainian alphabetical order

Every displayed list of title names or tags goes through `Alphabetical.Comparer`: `uk-UA`
collation, case ignored, numbers by value. Ordinal order puts ґ, є, і, ї after я; the invariant
culture misplaces ґ and ї; without numeric ordering "s10" sorts before "s2". Cyrillic
comes before Latin. The order is a display concern, so the bot applies it, not Core. Relies on ICU,
which the `dotnet/runtime` image ships.

## Constraints Telegram imposes

| | |
|---|---|
| `callback_data` | 1–64 bytes, any content |
| Inline keyboard | max 8 buttons per row, 100 per message |
| Blank button | needs `U+2800`; a space is trimmed and an empty label is rejected |
| HTML parse mode | `&`, `<`, `>` must be escaped in every interpolated value or the send is rejected |
| Entity offsets | UTF-16 code units, which is what C# string indexing uses |
| Deep links | `?start=` opens the *private* chat, so it cannot act inside a group |

`TelegramHtml.Escape` handles the three characters by hand rather than through
`WebUtility.HtmlEncode`, which also turns apostrophes into entities and makes no promise about
Cyrillic.

## Decide with numbers

Several arguments were settled by measuring rather than reasoning, and the numbers are recorded
so the same debate does not recur.

| | |
|---|---|
| bot → Core, in Compose, including Core's work | 2–7 ms (traced) |
| a Core SQL query | 1–5 ms; ~80 ms the first time after a restart |
| bot_db command | ~2 ms median |
| one call to api.telegram.org | ~50 ms typical, 40–160 ms, one of ~150 took 7 s |
| a page button press, end to end | ~110 ms: edit the message, then answer the press — ~90 % Telegram |
| a forwarded release | ~3 s, of which the model is ~330 ms and the rest the AI rate limit (3 s apart at 20/min) |
| image rebuild, nothing changed | ~1.5 s |
| image rebuild, build context changed | ~25 s |
| `compose up -d` returns / app actually ready | 0.9 s / 2.0 s |

The traced rows come from the telemetry dashboard, 2026-10-03/04, ~120 updates. Local work — an
extra Core read, or a cache write — cannot be the deciding factor in a design; Telegram and the AI
rate limit are where time goes, and a slow press is almost always one waiting behind something
else. The last row means readiness is waited for, not slept on — Compose healthchecks with `up --wait` for Core and the databases, the bot's `Application started` line for the bot, which serves no HTTP —
and that `.dockerignore` earns its keep: the test project and docs sit in the build context but
in neither image, and left in they cost a full rebuild every time a snapshot changed.

## `CallbackDataCache` stays

Ids never overflow it: a button that carries more than its id writes ids in 22 characters
(`ShortId`) instead of 32 hex. What still overflows is free text — a long search or tag filter,
carried by every list, step and details button opened from it, a long `/duplicates` filter, and a
forwarded release waiting for its title to be picked — so the table, its sweeper and the `r:`
decode branch stay, and such buttons expire after two days.
