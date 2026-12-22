#!/usr/bin/env bash
# Decodes the UI screenshots that CI prints into the build log.
# Usage: tools/fetch_screenshots.sh <job-id> <out-dir>   (job id from the "build" check run)
set -euo pipefail
repo="${GITHUB_REPOSITORY:?set GITHUB_REPOSITORY to owner/name}"
mkdir -p "$2"
gh api "repos/$repo/actions/jobs/$1/logs" | grep -o 'SHOT [^ ]*\.png [A-Za-z0-9+/=]*' | while read -r _ name data; do
  printf '%s' "$data" | base64 -d > "$2/$name"
done
ls -la "$2"
