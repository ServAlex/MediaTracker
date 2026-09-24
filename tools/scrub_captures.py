#!/usr/bin/env python3
"""Replace real identities in captured sessions with stable stand-ins.

Ids are remapped wherever they appear so a scrubbed file stays internally consistent:
the handler looks chat roles up by chat id, so update, bot DB rows and outbound calls
must all move together. Strings are only touched under identity-bearing keys, never
inside message text, whose entity offsets would no longer line up.

Public source channels are left alone: their names feed the parser and appear in the
recorded answers, and they are published channels rather than anyone's private data.
"""
import json
import pathlib
import sys

IDS = {
    421490298: 100000001,        # the human driving the bot
    -5586738619: -1000000001,    # the private test group
    -5403452235: -1000000002,    # a second group, created to record the join updates
}

STRINGS = {
    "Alex": "Test",
    "Servirog": "User",
    "AlexServirog": "testuser",
    "Media tracker test chat": "Test Chat",
    "Media tracker info": "Test Chat Two",
}

STRING_KEYS = {"first_name", "last_name", "username", "title", "ChatName"}


def scrub(node, key=None):
    if isinstance(node, dict):
        return {k: scrub(v, k) for k, v in node.items()}
    if isinstance(node, list):
        return [scrub(v, key) for v in node]
    if isinstance(node, bool):
        return node
    if isinstance(node, int):
        return IDS.get(node, node)
    if isinstance(node, str) and key in STRING_KEYS:
        return STRINGS.get(node, node)
    return node


def main(source, destination):
    source, destination = pathlib.Path(source), pathlib.Path(destination)
    destination.mkdir(parents=True, exist_ok=True)

    files = sorted(source.glob("*.json"))
    for path in files:
        original = path.read_text(encoding="utf-8")
        scrubbed = json.dumps(
            scrub(json.loads(original)), ensure_ascii=False, indent=2) + "\n"
        (destination / path.name).write_text(scrubbed, encoding="utf-8")

    remaining = [
        (path.name, needle)
        for path in destination.glob("*.json")
        for needle in [*(str(i) for i in IDS), *STRINGS]
        if needle in path.read_text(encoding="utf-8")
    ]

    print(f"scrubbed {len(files)} file(s) into {destination}")
    for name, needle in remaining:
        print(f"  LEFTOVER {name}: {needle}")
    return 1 if remaining else 0


if __name__ == "__main__":
    sys.exit(main(*(sys.argv[1:] or ["captures", "captures/scrubbed"])))
