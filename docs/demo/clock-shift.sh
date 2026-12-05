#!/usr/bin/env bash
# Moves the school clock (dev only) to 07:30 of a day relative to the current school date.
# Uses POST /api/dev/clock, so the API and the web client follow it without a restart.
#
# Usage: docs/demo/clock-shift.sh forward | back | +N | -N [HH:MM]
#   forward  = +1 day,  back = -1 day,  +N / -N = N days (e.g. +7, -3)
#   HH:MM    optional time of day (default 07:30)
# Examples:  docs/demo/clock-shift.sh forward      docs/demo/clock-shift.sh -5 08:10
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

[ $# -ge 1 ] || { sed -n '2,9p' "$0" | sed 's/^# \{0,1\}//'; exit 1; }
case "$1" in
  forward) DAYS=1 ;;
  back) DAYS=-1 ;;
  [+-]*[0-9]) DAYS="${1#+}" ;;
  *) echo "Unknown step '$1': use forward, back, +N or -N." >&2; exit 1 ;;
esac
[[ "$DAYS" =~ ^-?[0-9]+$ ]] || { echo "Days must be a whole number." >&2; exit 1; }
TIME="${2:-07:30}"
[[ "$TIME" =~ ^[0-2][0-9]:[0-5][0-9]$ ]] || { echo "Time must be HH:MM." >&2; exit 1; }

BASE="http://localhost:$API_PORT/api/dev/clock"
CURRENT="$(curl -fs "$BASE" | python3 -c 'import sys,json; print(json.load(sys.stdin)["schoolToday"])')" \
  || { echo "API not reachable on :$API_PORT (or dev clock disabled)." >&2; exit 1; }
TARGET="$(date -d "$CURRENT $DAYS day" +%Y-%m-%d)"

RESULT="$(curl -fs -X POST -H 'Content-Type: application/json' \
  -d "{\"schoolTime\":\"${TARGET}T${TIME}:00\"}" "$BASE")" \
  || { echo "Could not set the clock." >&2; exit 1; }
echo "School clock: $CURRENT -> $TARGET $TIME ($(echo "$RESULT" | python3 -c 'import sys,json; print(json.load(sys.stdin)["schoolNow"])'))"
