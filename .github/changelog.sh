#!/usr/bin/env bash
# Prints the part of CHANGELOG.md about one version. Fails when there is none.
set -euo pipefail
notes=$(awk -v v="$1" '{ sub(/\r$/, "") } /^## / { on = ($2 == v); next } on' CHANGELOG.md)
if [ -z "${notes//[[:space:]]/}" ]; then
  echo "::error::CHANGELOG.md has nothing about version $1" >&2
  exit 1
fi
printf '%s\n' "$notes"
