#!/usr/bin/env bash
set -euo pipefail

# Checks that the desktop app starts and keeps running. It uses a temporary home folder on macOS and Linux.
# Usage: smoke-test-desktop.sh <path to Stunstick> [arguments]

[[ $# -gt 0 ]] || { echo "Usage: smoke-test-desktop.sh <path to Stunstick>" >&2; exit 1; }
seconds=10

work="$(mktemp -d)"
# Windows can refuse to delete the current folder or a file that was just closed. That is no failed check.
trap 'cd /; rm -rf "$work" || true' EXIT
mkdir -p "$work/home/Library/Application Support" "$work/home/.config" "$work/tmp"

if [[ "$(uname -s)" == Darwin || "$(uname -s)" == Linux ]]; then
  export HOME="$work/home" CFFIXED_USER_HOME="$work/home" XDG_CONFIG_HOME="$work/home/.config" TMPDIR="$work/tmp"
fi

"$@" > "$work/log.txt" 2>&1 &
app=$!
for ((i = 0; i < seconds; i++)); do
  sleep 1
  if ! kill -0 "$app" 2>/dev/null; then
    echo "FAILED: the app closed after $((i + 1)) seconds" >&2
    cat "$work/log.txt" >&2
    exit 1
  fi
done
kill "$app"
wait "$app" 2>/dev/null || true

if grep -iE 'exception|error:' "$work/log.txt" >&2; then
  echo "FAILED: the app reported an error" >&2
  exit 1
fi
echo "ok: the desktop app starts"
