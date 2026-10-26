#!/bin/bash
set -e

# The release tag: the commit's date, today unless given
TAG=${1:-$(date +%Y.%m.%d)}

git tag --points-at HEAD | grep -qx "$TAG" || echo "Warning: HEAD is not tagged ${TAG}"

for app in core:MediaTrackerCore telegram-bot:MediaTrackerTelegramBot; do
  IMAGE="registry.obelisk/media-tracker-${app%%:*}:${TAG}"
  echo "Building image: ${IMAGE}"
  docker build -t "${IMAGE}" -f "${app#*:}/Dockerfile" .
  echo "Pushing image: ${IMAGE}"
  docker push "${IMAGE}"
done

echo "Done. Set ${TAG} in deploy/core/deployment.yaml and deploy/bot/deployment.yaml."
