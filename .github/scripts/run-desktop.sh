#!/usr/bin/env bash
# Runs a desktop player and copies what it leaves in the persistent data folder into the working directory: the results
# file, the viewer streams of a benchmark and the screenshots. Exits with the player's code; a test run whose results
# hold a failure exits with 1.
# Usage: run-desktop.sh <folder to search for results> <command that starts the player...>
# Environment: APP_MODE (benchmark or test), APP_SUITE. macOS runs it with Bash 3.2.
set -uo pipefail
SEARCH_ROOT=$1
shift

if [ "$APP_MODE" = benchmark ]; then
  LOG_FILE="$PWD/benchmark.log"; RESULT_FILE=benchmarkResults.json; MODE_ARGS=(-benchmarkSuite "$APP_SUITE")
else
  LOG_FILE="$PWD/test.log"; RESULT_FILE=testResults.xml; MODE_ARGS=(-batchmode)
fi

echo "Running ($APP_MODE): $*"
"$@" "${MODE_ARGS[@]}" -logFile "$LOG_FILE"
CODE=$?

echo "=== $LOG_FILE (full) ==="
cat "$LOG_FILE" 2>/dev/null || echo "$LOG_FILE not found"

SCREENSHOTS=
FOUND=$(find "$SEARCH_ROOT" -name "$RESULT_FILE" 2>/dev/null | head -1)
if [ -n "$FOUND" ]; then
  cp "$FOUND" "./$RESULT_FILE" && echo "Copied: $FOUND"
else
  echo "WARNING: $RESULT_FILE not found"
fi

if [ "$APP_MODE" = benchmark ]; then
  if [ -n "$FOUND" ]; then
    mkdir -p benchmark-streams
    cp "$(dirname "$FOUND")"/run-*.js benchmark-streams/ 2>/dev/null
    SCREENSHOTS="$(dirname "$FOUND")/Screenshots"
  fi
else
  SCREENSHOTS=$(find "$SEARCH_ROOT" -name Screenshots -type d 2>/dev/null | head -1)
fi
if [ -d "$SCREENSHOTS" ]; then
  mkdir -p screenshots
  cp "$SCREENSHOTS"/*.png screenshots/ 2>/dev/null
fi

if [ "$APP_MODE" = test ] && [ -f "$RESULT_FILE" ]; then
  FAILURES=$(grep -c '<failure' "$RESULT_FILE")
  [ "$FAILURES" -gt 0 ] && { echo "ERROR: $FAILURES test failure(s)"; exit 1; }
fi
exit "$CODE"
