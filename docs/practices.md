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
variant plus one class deriving from `CallbackHandler<T>`. Both are found by assembly scanning
in `AddTelegramWorkerFeature`, so neither the dispatchers nor the registration change.

A test walks the `JsonDerivedType` attributes on `ReplyData` and fails if a variant has no
handler — the closed hierarchy makes exhaustiveness checkable, which the old `switch` could
only discover when someone pressed the button.

Message handler order only matters between handlers that could match the same message. The
command prefixes are mutually exclusive and share the default `Order`; `RenameReplyHandler`
matches any reply whatever its text, so it sits last.

## Two invariants that the tests cannot defend

- **`ITelegramBotClient` travels in the context, never from DI.** Capture and the tests both
  work by substituting the client that arrives from the update loop. Resolving it from the
  container would leave both silently observing nothing — and still passing.
- **Every callback query gets answered, in a `finally`.** Telegram spins the button until it
  is answered, so a handler that throws must not skip it. A failure to answer is logged, not
  thrown, or it would replace whatever the handler was failing with.

## Callback payloads carry ids, not display text

Payloads hold the title id and, where it is the point of the button, the target status. Names,
links and prior states are read at press time.

Two reasons, in order of importance. **Correctness:** a name baked into a button is a snapshot
from when the keyboard was drawn, so renaming a title left buttons reporting a move that never
happened. **Fit:** `callback_data` is 64 bytes, an id alone is 32, and title names run 16–122
bytes (avg 55) — a name never had room, so every such payload spilled to `CallbackDataCache`
and expired after two days. Every payload is now inline, the largest 47 bytes.

Changing a variant's shape breaks every button already sitting in chat history; they decode to
nothing and answer "button expired, regenerate". That is acceptable in development and is worth
a moment's thought before release.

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
| bot → Core, in Compose | ~3 ms median |
| bot_db command | ~2 ms median |
| one round trip to api.telegram.org | ~124 ms |
| a button press | ≥2 Telegram hops, so ~250 ms floor |
| image rebuild, nothing changed | ~1.5 s |
| image rebuild, build context changed | ~25 s |
| `compose up -d` returns / app actually ready | 0.9 s / 2.0 s |

The first four mean local work — an extra Core read, or a cache write — cannot be the deciding
factor in a design. The last means readiness is waited for by polling the log, not by sleeping,
and that `.dockerignore` earns its keep: the test project and docs sit in the build context but
in neither image, and left in they cost a full rebuild every time a snapshot changed.

## Open questions

- **The callback codec.** `ReplyDataCodec` reflects over each record's primary constructor to
  encode `disc:value:value` inline. It works and nothing overflows it any more, but the design
  is unsettled — an abstract `Parse`/`Serialize` per variant, or polymorphic JSON for both paths,
  would both remove the reflection.
- **`CallbackDataCache` is unused in practice.** Nothing overflows into it now. It is kept for
  payloads not yet invented; if none appear, the table, the sweeper and the `r:` decode branch
  can go.
- **Nothing refreshes a message in place except the button that was pressed.** Approving ids
  rewrites its own message, but a title card elsewhere in the chat still shows the old state.
