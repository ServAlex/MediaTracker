#!/bin/bash
# Runs the bot's characterization suite and Core's tests. Each starts its own Postgres
# container, so Docker must be running. Extra arguments go to dotnet test, e.g. --filter.
set -e
cd "$(dirname "$0")"

dotnet test MediaTracker.slnx --nologo -v q "$@"
