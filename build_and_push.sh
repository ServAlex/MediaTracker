#!/bin/bash
set -e

# The release tag: the commit's date, today unless given
TAG=${1:-$(date +%Y.%m.%d)}

git tag --points-at HEAD | grep -qx "$TAG" || echo "Warning: HEAD is not tagged ${TAG}"
COMMIT="$(git rev-parse --short HEAD)$(git diff --quiet HEAD || echo -dirty)"

for app in core:MediaTrackerCore telegram-bot:MediaTrackerTelegramBot; do
  IMAGE="registry.obelisk/media-tracker-${app%%:*}:${TAG}"
  echo "Building image: ${IMAGE}"
  docker build -t "${IMAGE}" --build-arg RELEASE="${TAG}" --build-arg COMMIT="${COMMIT}" -f "${app#*:}/Dockerfile" .
  echo "Pushing image: ${IMAGE}"
  docker push "${IMAGE}"
done

echo "Done. Set ${TAG} as both newTag in deploy/kustomization.yaml."
