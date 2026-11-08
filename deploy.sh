#!/bin/bash
# Tags HEAD, pushes it with the tag, and builds and pushes the images under that tag.
set -e
cd "$(dirname "$0")"

if [ -z "$1" ]; then
	echo "Usage: $0 <tag>"
	exit 1
fi

git tag "$1"
git push
git push origin "$1"
./start_docker.sh
./build_and_push.sh "$1"
