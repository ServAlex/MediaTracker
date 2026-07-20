#!/bin/bash
set -e

# Use first argument as tag, default to "latest"
TAG=${1:-latest}

IMAGE="registry.obelisk/url-notes-bot:${TAG}"

echo "Using tag: ${TAG}"
echo "Building image: ${IMAGE}"

sudo chmod -R a+rx dbdata

docker build \
  -t ${IMAGE} \
  --build-arg APP_UID=1000 \
  -f UrlNotesBot/Dockerfile .

echo "Pushing image: ${IMAGE}"
docker push ${IMAGE}

echo "Done."
