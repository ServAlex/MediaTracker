#!/usr/bin/env python3
"""Summarizes an inspectcode SARIF report: findings worth reading, then counts of the usual noise."""
import collections
import json
import sys

# Reflection-registered handlers, EF entities, JSON and config models look unused to a static
# inspector; caller-info arguments are passed on purpose to name telemetry spans.
NOISE = {
    "UnusedType.Global", "UnusedMember.Global", "UnusedMember.Local",
    "ClassNeverInstantiated.Global", "ClassNeverInstantiated.Local",
    "UnusedAutoPropertyAccessor.Global", "NotAccessedPositionalProperty.Global",
    "NotAccessedPositionalProperty.Local", "PropertyCanBeMadeInitOnly.Global",
    "AutoPropertyCanBeMadeGetOnly.Global", "MemberCanBePrivate.Global",
    "UnusedMethodReturnValue.Global", "UnusedParameter.Global",
    "CollectionNeverUpdated.Global", "ExplicitCallerInfoArgument",
}

results = json.load(open(sys.argv[1]))["runs"][0]["results"]
shown = [r for r in results if r["ruleId"] not in NOISE]
noise = collections.Counter(r["ruleId"] for r in results if r["ruleId"] in NOISE)

order = {"error": 0, "warning": 1, "note": 2}
for r in sorted(shown, key=lambda r: (order.get(r.get("level"), 3), r["ruleId"])):
    location = r["locations"][0]["physicalLocation"]
    print(f'{r.get("level", "note"):7} {r["ruleId"]}  {location["artifactLocation"]["uri"]}:'
          f'{location["region"]["startLine"]}  {r["message"]["text"][:140]}')

print(f"\n{len(shown)} to read; {sum(noise.values())} usual false positives:")
for rule, count in noise.most_common():
    print(f"  {count:4} {rule}")
