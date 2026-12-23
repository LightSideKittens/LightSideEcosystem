#!/usr/bin/env bash
# Runs the app on Firebase Test Lab as game-loop tests, one test per part, the parts in parallel, each in a results
# directory of its own: $RESULTS_DIR for a single part, $RESULTS_DIR-part<k> otherwise. Appends FIREBASE_RESULTS_DIR (the
# first) and FIREBASE_RESULTS_DIRS (all) to $GITHUB_ENV before anything that can fail on the devices' side.
# Exits with the first failing part's code; a part that outlasts the wait is a warning and keeps what completed.
# Usage: firebase-loops.sh <iOS|Android> <build path>
# Environment: APP_MODE, APP_SUITE, APP_ISOLATED, APP_TIMEOUT (seconds), SELECTED_DEVICES, LEGACY_ANDROID_DEVICES,
# RESULTS_DIR, FIREBASE_RESULTS_BUCKET. macOS runs it with Bash 3.2.
set -uo pipefail
PLATFORM=$1
BUILD_PATH=$2

if [ "$PLATFORM" = iOS ]; then
  APP="$GITHUB_WORKSPACE/UniText.ipa"
  RUN=(gcloud beta firebase test ios run)
  LIMIT=gtimeout
  command -v gtimeout >/dev/null 2>&1 || brew install coreutils
else
  APP=$(find "$BUILD_PATH" -name "*.apk" | head -1)
  RUN=(gcloud firebase test android run)
  LIMIT=timeout
fi
[ -f "$APP" ] || { echo "ERROR: no app to run for $PLATFORM"; exit 1; }
echo "App: $APP"

TIMEOUT_MINUTES=$((APP_TIMEOUT / 60))
[ "$TIMEOUT_MINUTES" -lt 5 ] && TIMEOUT_MINUTES=10
WAIT_SECONDS=$((APP_TIMEOUT + 600))

# Game-loop scenario = benchmark suite: 1 = all, 2 = text pipeline, 3 = glyph rasterization, 4 = motion, 5 = scenarios, 6 = animation, 7 = look calibration.
# Isolated: the launches the build lists (isolated-scenarios.py), 5 timing launches of every case and 3 memory launches of
# every arm, whole cases per part so one phone per model runs every launch of a case, each part finishing well inside the
# test timeout (Test Lab cancels a test's remaining launches at the timeout and still reports it passed).
SCENARIO=1
PART_LAUNCHES=
if [ "$APP_MODE" = benchmark ]; then
  case "$APP_SUITE" in
    text) SCENARIO=2; PART_LAUNCHES=3 ;;
    glyph) SCENARIO=3; PART_LAUNCHES=12 ;;
    motion) SCENARIO=4 ;;
    scenarios) SCENARIO=5; PART_LAUNCHES=18 ;;
    animation) SCENARIO=6 ;;
    look) SCENARIO=7 ;;
  esac
fi
PARTS=("$SCENARIO")
if [ "$APP_MODE" = benchmark ] && [ "$APP_ISOLATED" = true ]; then
  [ -n "$PART_LAUNCHES" ] || { echo "ERROR: suite $APP_SUITE has no isolated launches"; exit 1; }
  LAUNCHES=$(find "$BUILD_PATH" -name isolated-launches.json | head -1)
  [ -n "$LAUNCHES" ] || { echo "ERROR: the build carries no isolated-launches.json"; exit 1; }
  LISTED=$(python3 .github/scripts/isolated-scenarios.py "$LAUNCHES" "$APP_SUITE" "$PART_LAUNCHES" 5 3) || exit 1
  IFS=$'\n' read -r -d '' -a PARTS <<< "$LISTED"
fi
echo "Scenarios (mode=$APP_MODE suite=$APP_SUITE isolated=$APP_ISOLATED):"
printf '%s\n' "${PARTS[@]}"

DIRS=()
for k in "${!PARTS[@]}"; do
  if [ "${#PARTS[@]}" -gt 1 ]; then DIRS+=("$RESULTS_DIR-part$k"); else DIRS+=("$RESULTS_DIR"); fi
done
echo "FIREBASE_RESULTS_DIR=${DIRS[0]}" >> "$GITHUB_ENV"
echo "FIREBASE_RESULTS_DIRS=${DIRS[*]}" >> "$GITHUB_ENV"

LISTED=$(python3 .github/scripts/firebase-devices.py args "$PLATFORM" --devices "$SELECTED_DEVICES" --legacy "$LEGACY_ANDROID_DEVICES") || exit 1
IFS=$'\n' read -r -d '' -a DEVICES <<< "$LISTED"
echo "Devices: ${DEVICES[*]}"

for k in "${!PARTS[@]}"; do
  echo "Part $k: scenarios ${PARTS[$k]} -> ${DIRS[$k]}"
  (
    "$LIMIT" --signal=INT --kill-after=30s "${WAIT_SECONDS}s" "${RUN[@]}" --type game-loop --app "$APP" "${DEVICES[@]}" \
      --scenario-numbers="${PARTS[$k]}" --timeout "${TIMEOUT_MINUTES}m" \
      --results-bucket="$FIREBASE_RESULTS_BUCKET" --results-dir="${DIRS[$k]}" > "firebase_output_$k.log" 2>&1
    echo $? > "firebase_exit_$k"
  ) &
done
wait

CODE=0
for k in "${!PARTS[@]}"; do
  echo "----- part $k -----"
  cat "firebase_output_$k.log"
  PART_CODE=$(cat "firebase_exit_$k")
  if [ "$PART_CODE" -eq 124 ]; then
    echo "::warning::Firebase part $k outlasted ${WAIT_SECONDS}s; collecting completed device results"
  elif [ "$PART_CODE" -ne 0 ]; then
    echo "Firebase exit code of part $k: $PART_CODE"
    [ "$CODE" -eq 0 ] && CODE=$PART_CODE
  fi
done
cat firebase_output_*.log > firebase_output.log
exit "$CODE"
